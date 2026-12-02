namespace SIR.Reporting.Schema;

public sealed record TtxFieldDescriptor(string Name, string RawType, int? Length);

public static class TtxSchemaImporter
{
    /// <summary>
    /// Lee el contenido de un archivo .TTX legado de Crystal Reports y extrae sus campos declarados.
    /// </summary>
    /// <param name="ttxContent">Contenido textual del archivo .TTX.</param>
    /// <returns>Lista ordenada de descriptores de campo.</returns>
    public static IReadOnlyList<TtxFieldDescriptor> ParseFields(string ttxContent)
    {
        ArgumentNullException.ThrowIfNull(ttxContent);
        var fields = new List<TtxFieldDescriptor>();

        using var reader = new StringReader(ttxContent);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';')) continue;

            var parts = trimmed.Split('\t', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            var name = parts[0].Trim();
            var rawType = parts[1].Trim().ToLowerInvariant();
            int? length = parts.Length >= 3 && int.TryParse(parts[2].Trim(), out var parsedLen) ? parsedLen : null;
            fields.Add(new TtxFieldDescriptor(name, rawType, length));
        }

        return fields;
    }

    /// <summary>
    /// Convierte un archivo .TTX legado de Reportes/Estructura en una definición declarativa .report.json
    /// lista para versionarse en Git y desconectarse de Crystal Reports.
    /// </summary>
    /// <param name="reportCode">Código del reporte (por ejemplo PP_RPT_CONTABLEDETPAGREG).</param>
    /// <param name="title">Título comercial del reporte.</param>
    /// <param name="ttxContent">Contenido del archivo .TTX.</param>
    /// <param name="archetype">Arquetipo visual sugerido.</param>
    /// <returns>Definición declarativa generada.</returns>
    public static ReportDefinition ImportFromContent(
        string reportCode,
        string title,
        string ttxContent,
        ReportArchetype archetype = ReportArchetype.Tabular)
    {
        var fields = ParseFields(ttxContent);
        var columns = fields.Select(f =>
        {
            Type? mappedType = f.RawType switch
            {
                "number" or "currency" or "double" or "float" => typeof(decimal),
                "long" or "short" or "int" or "integer" => typeof(int),
                "date" or "datetime" => typeof(DateOnly),
                _ => typeof(string),
            };
            return AutoSchemaBuilder.InferColumn(f.Name, mappedType, f.Length ?? 0);
        }).ToArray();

        return new ReportDefinition
        {
            ReportCode = reportCode,
            Version = "v1",
            Title = title,
            Archetype = archetype,
            Orientation = columns.Length > 8 ? ReportOrientation.Landscape : ReportOrientation.Portrait,
            Columns = columns,
        };
    }

    /// <summary>
    /// Lee un archivo .TTX desde disco (en tiempo de diseño o migración) y produce su definición declarativa.
    /// </summary>
    /// <param name="ttxFilePath">Ruta física del archivo .TTX.</param>
    /// <param name="title">Título del reporte; si es nulo se deriva del nombre del archivo.</param>
    /// <returns>Definición declarativa generada.</returns>
    public static ReportDefinition ImportFromFile(string ttxFilePath, string? title = null)
    {
        var code = Path.GetFileNameWithoutExtension(ttxFilePath).ToUpperInvariant();
        var content = File.ReadAllText(ttxFilePath);
        return ImportFromContent(code, title ?? AutoSchemaBuilder.ToHumanLabel(code), content);
    }
}
