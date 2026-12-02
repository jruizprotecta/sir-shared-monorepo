using System.Globalization;
using System.Text.RegularExpressions;

namespace SIR.Reporting.Schema;

public static partial class SeacsaValueFormatter
{
    private static readonly CultureInfo PeruCulture = CultureInfo.GetCultureInfo("es-PE");

    /// <summary>
    /// Formatea un valor crudo según el tipo de formato de reporte corporativo SEACSA.
    /// </summary>
    /// <param name="value">Valor proveniente de un DTO, parámetro o cursor Oracle.</param>
    /// <param name="format">Formato de presentación configurado.</param>
    /// <param name="currencySymbol">Símbolo monetario opcional para montos.</param>
    /// <returns>Cadena formateada lista para imprimirse en PDF o HTML.</returns>
    public static string Format(object? value, ReportFieldFormat format, string? currencySymbol = null)
    {
        if (value is null) return string.Empty;

        return format switch
        {
            ReportFieldFormat.Currency => FormatCurrency(value, currencySymbol),
            ReportFieldFormat.Integer => FormatInteger(value),
            ReportFieldFormat.Date => FormatDate(value),
            ReportFieldFormat.Period => FormatPeriod(value),
            ReportFieldFormat.Code => value.ToString()?.Trim() ?? string.Empty,
            _ => value.ToString()?.Trim() ?? string.Empty,
        };
    }

    /// <summary>
    /// Intenta convertir un valor crudo a decimal para agregaciones y gráficos.
    /// </summary>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="number">Valor numérico resultante cuando la conversión tiene éxito.</param>
    /// <returns>Verdadero si el valor representa un número válido.</returns>
    public static bool TryToDecimal(object? value, out decimal number)
    {
        switch (value)
        {
            case null:
                number = 0m;
                return false;
            case decimal d:
                number = d;
                return true;
            case int i:
                number = i;
                return true;
            case long l:
                number = l;
                return true;
            case short s:
                number = s;
                return true;
            case double db:
                number = Convert.ToDecimal(db);
                return true;
            case float f:
                number = Convert.ToDecimal(f);
                return true;
            default:
                var text = value.ToString()?.Trim();
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out number)
                    || decimal.TryParse(text, NumberStyles.Number, PeruCulture, out number);
        }
    }

    /// <summary>
    /// Reemplaza marcadores {{clave}} dentro de un párrafo legal o descriptivo.
    /// </summary>
    /// <param name="template">Texto con marcadores entre llaves dobles.</param>
    /// <param name="values">Diccionario de valores disponibles.</param>
    /// <returns>Texto interpolado.</returns>
    public static string Interpolate(string template, IReadOnlyDictionary<string, string?> values)
    {
        if (string.IsNullOrEmpty(template) || values.Count == 0) return template;
        return PlaceholderRegex().Replace(template, match =>
        {
            var key = match.Groups[1].Value.Trim();
            return values.TryGetValue(key, out var val) && val is not null ? val : string.Empty;
        });
    }

    /// <summary>
    /// Formatea un importe decimal con separador de miles y dos decimales.
    /// </summary>
    /// <param name="value">Valor numérico o cadena convertible.</param>
    /// <param name="currencySymbol">Prefijo de moneda opcional.</param>
    /// <returns>Importe formateado.</returns>
    private static string FormatCurrency(object value, string? currencySymbol)
    {
        if (!TryToDecimal(value, out var dec)) return value.ToString() ?? string.Empty;
        var formatted = dec.ToString("#,##0.00", CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(currencySymbol) ? formatted : $"{currencySymbol} {formatted}";
    }

    /// <summary>
    /// Formatea un número entero con separador de miles.
    /// </summary>
    /// <param name="value">Valor numérico.</param>
    /// <returns>Entero formateado.</returns>
    private static string FormatInteger(object value)
    {
        if (!TryToDecimal(value, out var dec)) return value.ToString() ?? string.Empty;
        return Math.Truncate(dec).ToString("#,##0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formatea fechas DateOnly, DateTime, ISO YYYY-MM-DD o cadenas compactas YYYYMMDD de Oracle.
    /// </summary>
    /// <param name="value">Fecha en formato CLR o texto.</param>
    /// <returns>Fecha en formato dd/MM/yyyy.</returns>
    private static string FormatDate(object value)
    {
        if (value is DateOnly dOnly) return dOnly.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (value is DateTime dt) return dt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (value is DateTimeOffset dto) return dto.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        var text = value.ToString()?.Trim() ?? string.Empty;
        if (text.Length == 8 && DateOnly.TryParseExact(text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var compact))
            return compact.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso))
            return iso.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        return text;
    }

    /// <summary>
    /// Formatea un periodo compacto YYYYMM como YYYY-MM.
    /// </summary>
    /// <param name="value">Valor del periodo.</param>
    /// <returns>Periodo formateado.</returns>
    private static string FormatPeriod(object value)
    {
        var text = value.ToString()?.Trim() ?? string.Empty;
        return text.Length == 6 && text.All(char.IsDigit) ? $"{text[..4]}-{text[4..]}" : text;
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_.\-]+)\s*\}\}")]
    private static partial Regex PlaceholderRegex();
}
