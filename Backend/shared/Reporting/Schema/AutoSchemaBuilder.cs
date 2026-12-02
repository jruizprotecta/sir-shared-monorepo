using System.Reflection;
using System.Text.RegularExpressions;
using SIR.SharedKernel.Data;

namespace SIR.Reporting.Schema;

public static partial class AutoSchemaBuilder
{
    /// <summary>
    /// Construye automáticamente una definición de reporte en memoria a partir del tipo de DTO
    /// (reemplazo directo de la generación dinámica de archivos .ttx en Crystal Reports).
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO o entidad del microservicio.</typeparam>
    /// <param name="reportCode">Código del reporte.</param>
    /// <param name="title">Título visible del reporte.</param>
    /// <param name="subtitle">Subtítulo opcional.</param>
    /// <param name="watermark">Marca de agua opcional (por ejemplo PROVISIONAL o DEFINITIVO).</param>
    /// <returns>Definición declarativa inferida en memoria.</returns>
    public static ReportDefinition BuildFromType<TItem>(
        string reportCode,
        string title,
        string? subtitle = null,
        string? watermark = null)
    {
        var properties = typeof(TItem).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

        var columns = properties.Select(BuildColumnFromProperty).ToArray();
        var orientation = columns.Length > 8 ? ReportOrientation.Landscape : ReportOrientation.Portrait;

        return new ReportDefinition
        {
            ReportCode = reportCode,
            Version = "auto-v1",
            Title = title,
            Subtitle = subtitle,
            Archetype = ReportArchetype.Tabular,
            Orientation = orientation,
            Watermark = watermark,
            Columns = columns,
        };
    }

    /// <summary>
    /// Infiere formato, alineación, ancho relativo y totalización a partir del nombre y tipo de una columna.
    /// </summary>
    /// <param name="fieldName">Nombre del campo o propiedad.</param>
    /// <param name="clrType">Tipo CLR cuando proviene de un DTO, o nulo si viene de un .TTX.</param>
    /// <param name="declaredLength">Longitud declarada en el .TTX o esquema.</param>
    /// <returns>Definición de columna inferida.</returns>
    public static ReportColumnDefinition InferColumn(string fieldName, Type? clrType = null, int declaredLength = 0)
    {
        var upper = fieldName.ToUpperInvariant();
        var nonNullType = clrType is null ? null : Nullable.GetUnderlyingType(clrType) ?? clrType;

        var format = InferFormat(upper, nonNullType);
        var alignment = format switch
        {
            ReportFieldFormat.Currency or ReportFieldFormat.Integer => ReportAlignment.Right,
            ReportFieldFormat.Code or ReportFieldFormat.Date or ReportFieldFormat.Period => ReportAlignment.Center,
            _ => ReportAlignment.Left,
        };

        var aggregate = format == ReportFieldFormat.Currency
            ? ReportAggregate.Sum
            : ReportAggregate.None;

        var width = format switch
        {
            ReportFieldFormat.Text when declaredLength >= 50 || upper.Contains("NOM") || upper.Contains("GLS") || upper.Contains("INST") || upper.Contains("DIR") => 2.2,
            ReportFieldFormat.Currency => 1.25,
            ReportFieldFormat.Date or ReportFieldFormat.Period => 1.0,
            ReportFieldFormat.Code or ReportFieldFormat.Integer => 0.9,
            _ => 1.3,
        };

        return new ReportColumnDefinition(
            Field: fieldName,
            Label: ToHumanLabel(fieldName),
            Format: format,
            Alignment: alignment,
            WidthWeight: width,
            Aggregate: aggregate);
    }

    /// <summary>
    /// Construye la columna a partir de una propiedad CLR, respetando SourceColumnAttribute si existe.
    /// </summary>
    /// <param name="property">Metadato de la propiedad.</param>
    /// <returns>Columna inferida.</returns>
    private static ReportColumnDefinition BuildColumnFromProperty(PropertyInfo property)
    {
        var sourceColumn = property.GetCustomAttribute<SourceColumnAttribute>()?.Name;
        var baseCol = InferColumn(sourceColumn ?? property.Name, property.PropertyType);
        return baseCol with { Field = property.Name };
    }

    /// <summary>
    /// Determina el formato SEACSA por prefijos estándar de columnas Oracle y tipo CLR.
    /// </summary>
    /// <param name="upperName">Nombre del campo en mayúsculas.</param>
    /// <param name="clrType">Tipo CLR no anulable.</param>
    /// <returns>Formato de presentación inferido.</returns>
    private static ReportFieldFormat InferFormat(string upperName, Type? clrType)
    {
        if (clrType == typeof(DateOnly) || clrType == typeof(DateTime) || clrType == typeof(DateTimeOffset))
            return ReportFieldFormat.Date;

        if (upperName.StartsWith("MTO_", StringComparison.Ordinal) || upperName.StartsWith("IMP_", StringComparison.Ordinal)
            || upperName.Contains("AMOUNT", StringComparison.Ordinal) || upperName.Contains("MONTO", StringComparison.Ordinal)
            || upperName.Contains("HABER", StringComparison.Ordinal) || upperName.Contains("DESCUENTO", StringComparison.Ordinal)
            || upperName.Contains("PAGO", StringComparison.Ordinal) && clrType == typeof(decimal))
            return ReportFieldFormat.Currency;

        if (clrType == typeof(decimal) || clrType == typeof(double) || clrType == typeof(float))
            return ReportFieldFormat.Currency;

        if (upperName.StartsWith("FEC_", StringComparison.Ordinal) || upperName.StartsWith("FECHA_", StringComparison.Ordinal)
            || upperName.EndsWith("DATE", StringComparison.Ordinal))
            return ReportFieldFormat.Date;

        if (upperName.StartsWith("PER_", StringComparison.Ordinal) || upperName.Contains("PERPAGO", StringComparison.Ordinal))
            return ReportFieldFormat.Period;

        if (upperName.StartsWith("COD_", StringComparison.Ordinal) || upperName.StartsWith("NUM_", StringComparison.Ordinal)
            || upperName.StartsWith("IND_", StringComparison.Ordinal) || upperName.StartsWith("EST_", StringComparison.Ordinal)
            || upperName.StartsWith("ABRV_", StringComparison.Ordinal) || upperName.EndsWith("ID", StringComparison.Ordinal)
            || upperName.EndsWith("ORDER", StringComparison.Ordinal) || upperName.EndsWith("NUMBER", StringComparison.Ordinal)
            || upperName == "STATUS")
            return ReportFieldFormat.Code;

        if (clrType == typeof(int) || clrType == typeof(long) || clrType == typeof(short))
            return ReportFieldFormat.Integer;

        return ReportFieldFormat.Text;
    }

    /// <summary>
    /// Convierte nombres técnicos (NUM_POLIZA, InstitutionName) en etiquetas legibles para el encabezado.
    /// </summary>
    /// <param name="rawName">Nombre técnico de propiedad o columna Oracle.</param>
    /// <returns>Etiqueta legible.</returns>
    public static string ToHumanLabel(string rawName)
    {
        var cleaned = PrefixRegex().Replace(rawName, string.Empty);
        cleaned = CamelSplitRegex().Replace(cleaned, "$1 $2").Replace('_', ' ').Trim();
        if (string.IsNullOrWhiteSpace(cleaned)) return rawName;

        var words = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            var w = words[i];
            words[i] = w.Length <= 3 && w.All(char.IsUpper)
                ? w
                : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant();
        }
        return string.Join(' ', words);
    }

    [GeneratedRegex(@"^(GLS|COD|NUM|MTO|FEC|IND|EST|IMP|ABRV)_", RegexOptions.IgnoreCase)]
    private static partial Regex PrefixRegex();

    [GeneratedRegex(@"([a-z0-9])([A-Z])")]
    private static partial Regex CamelSplitRegex();
}
