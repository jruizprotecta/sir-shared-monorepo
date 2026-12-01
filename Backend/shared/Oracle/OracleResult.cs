using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace SIR.Data.Oracle;

public sealed class OracleRow
{

    /// <summary>
    /// Copia los valores de la fila.
    /// </summary>
    /// <param name="values">Columnas y valores normalizados.</param>
    public OracleRow(IEnumerable<KeyValuePair<string, object?>> values) =>
        Values = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase));

    public IReadOnlyDictionary<string, object?> Values { get; }

    public object? this[string name] =>
        Values.TryGetValue(name, out var value) ? value : throw new InvalidDataException($"No existe la columna esperada: {name}.");

    /// <summary>
    /// Lee la columna como texto.
    /// </summary>
    /// <param name="name">Nombre de la columna.</param>
    /// <returns>Texto o nulo.</returns>
    public string? Text(string name) => this[name] is { } value ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee la columna como número decimal.
    /// </summary>
    /// <param name="name">Nombre de la columna.</param>
    /// <returns>Número o nulo.</returns>
    public decimal? Number(string name) => this[name] is { } value ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee la columna como fecha.
    /// </summary>
    /// <param name="name">Nombre de la columna.</param>
    /// <returns>Fecha o nulo.</returns>
    public DateTime? Date(string name) => this[name] is { } value ? Convert.ToDateTime(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee la columna con conversión estricta al tipo indicado.
    /// </summary>
    /// <typeparam name="T">Tipo .NET de destino.</typeparam>
    /// <param name="name">Nombre de la columna.</param>
    /// <returns>Valor convertido.</returns>
    [return: MaybeNull]
    public T Get<T>(string name) => ClrValue.Read<T>(this[name], name);
}

public sealed class OracleResult(
    IReadOnlyDictionary<string, object?> outputs,
    IReadOnlyDictionary<string, IReadOnlyList<OracleRow>> cursors)
{
    public IReadOnlyDictionary<string, object?> Outputs { get; } =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(outputs, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Obtiene las filas de un cursor; falla si el cursor no se abrió.
    /// </summary>
    /// <param name="name">Nombre del parámetro cursor.</param>
    /// <returns>Filas del cursor.</returns>
    public IReadOnlyList<OracleRow> Cursor(string name) =>
        cursors.TryGetValue(name, out var rows) ? rows : throw new InvalidDataException($"Falta cursor esperado: {name}.");

    /// <summary>
    /// Lee una salida como número.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Número o nulo.</returns>
    public decimal? Number(string name) =>
        Outputs.TryGetValue(name, out var value) && value is not null ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee una salida como texto.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Texto o nulo.</returns>
    public string? Text(string name) =>
        Outputs.TryGetValue(name, out var value) && value is not null ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee una salida como fecha.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Fecha o nulo.</returns>
    public DateTime? Date(string name) =>
        Outputs.TryGetValue(name, out var value) && value is not null ? Convert.ToDateTime(value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Lee una salida TIMESTAMP WITH TIME ZONE.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Fecha con offset o nulo.</returns>
    public DateTimeOffset? TimestampWithOffset(string name) =>
        Outputs.TryGetValue(name, out var value) && value is not null
            ? value is DateTimeOffset timestamp ? timestamp : throw new InvalidDataException("La salida no es un timestamp con offset.")
            : null;

    /// <summary>
    /// Lee una salida binaria como copia.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Bytes o nulo.</returns>
    public byte[]? Bytes(string name) =>
        Outputs.TryGetValue(name, out var value) && value is not null
            ? value is byte[] bytes ? (byte[])bytes.Clone() : throw new InvalidDataException("La salida no es binaria.")
            : null;

    /// <summary>
    /// Lee una salida con conversión estricta al tipo indicado.
    /// </summary>
    /// <typeparam name="T">Tipo .NET de destino.</typeparam>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>Valor convertido.</returns>
    [return: MaybeNull]
    public T Get<T>(string name) => Outputs.TryGetValue(name, out var value)
        ? ClrValue.Read<T>(value, name)
        : throw new InvalidDataException($"No existe el parámetro de salida: {name}.");

    /// <summary>
    /// Verifica el código de estado devuelto por el package.
    /// </summary>
    /// <param name="expectedCode">Código de éxito esperado.</param>
    /// <param name="code">Nombre del parámetro de código.</param>
    /// <param name="message">Nombre del parámetro de mensaje técnico.</param>
    public void EnsureSuccess(decimal expectedCode, string code = "p_onnumerror", string message = "p_ovmsjerror")
    {
        var value = Number(code);
        if (value is null || value != expectedCode) throw new OraclePackageException(value, Text(message));
    }
}

public sealed record OracleReadResult<T>(IReadOnlyList<T> Rows, OracleResult Execution);

public sealed class OraclePackageException(decimal? code, string? technicalMessage)
    : Exception("El package devolvió un resultado no exitoso.")
{
    public decimal? ErrorCode { get; } = code;

    public string? TechnicalMessage { get; } = technicalMessage;
}
