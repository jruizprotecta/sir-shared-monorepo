using System.Globalization;

namespace SIR.Data.Oracle;

public static class CursorMapping
{

    /// <summary>
    /// Lee un indicador '0'/'1' o 'S'/'N'; vacío o nulo se devuelve como nulo.
    /// </summary>
    /// <param name="row">Fila del cursor.</param>
    /// <param name="name">Nombre de la columna.</param>
    /// <returns>Indicador o nulo.</returns>
    public static bool? Flag(OracleRow row, string name) => row.Text(name)?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "0" or "N" => false,
        "1" or "S" => true,
        _ => throw new InvalidDataException("Indicador no reconocido."),
    };

    /// <summary>
    /// Convierte un número 0/1 en booleano.
    /// </summary>
    /// <param name="value">Número del package.</param>
    /// <returns>Indicador.</returns>
    public static bool Boolean(decimal? value) => value switch
    {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException("El indicador no es 0/1."),
    };

    /// <summary>
    /// Lee una fecha DATE o texto con los formatos configurados de la operación.
    /// </summary>
    /// <param name="row">Fila del cursor.</param>
    /// <param name="name">Nombre de la columna.</param>
    /// <param name="options">Reglas de configuración.</param>
    /// <param name="operation">Identificador de la operación.</param>
    /// <returns>Fecha o nulo.</returns>
    public static DateOnly? Date(OracleRow row, string name, RepositoryOptions options, string operation)
    {
        var value = row[name];
        if (value is null) return null;
        if (value is DateTime date) return DateOnly.FromDateTime(date);
        var text = row.Text(name)?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (DateOnly.TryParseExact(text, options.DateFormats(operation, name), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var result))
            return result;
        throw new InvalidDataException("Formato de fecha del cursor no confirmado.");
    }

    /// <summary>
    /// Proyecta la fila con el mapeo configurado; exige que todas las columnas estén mapeadas.
    /// </summary>
    /// <param name="row">Fila del cursor.</param>
    /// <param name="operation">Identificador de la operación.</param>
    /// <param name="options">Reglas de configuración.</param>
    /// <returns>Atributos JSON y valores.</returns>
    public static IReadOnlyDictionary<string, object?> Configured(OracleRow row, string operation, RepositoryOptions options)
    {
        var aliases = new Dictionary<string, string>(options.Aliases(operation), StringComparer.OrdinalIgnoreCase);
        if (aliases.Count == 0 || row.Values.Keys.Any(key => !aliases.ContainsKey(key)))
            throw new InvalidDataException("El cursor requiere un mapeo explícito de todas sus columnas.");
        var result = new Dictionary<string, object?>();
        foreach (var pair in aliases)
        {
            if (!result.TryAdd(pair.Value, row[pair.Key])) throw new InvalidDataException("El mapeo tiene atributos JSON duplicados.");
        }
        return result;
    }
}
