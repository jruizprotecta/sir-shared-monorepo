using System.Data;
using System.Text.RegularExpressions;
using Oracle.ManagedDataAccess.Client;

namespace SIR.Data.Oracle;

public sealed record ParameterSpec(string Name, OracleDbType Type, ParameterDirection Direction,
    object? Value = null, int? Size = null, byte? Precision = null, byte? Scale = null);

public sealed record OracleCallSpec(string Name, bool IsFunction, IReadOnlyList<ParameterSpec> Parameters, int TimeoutSeconds);

public interface IOracleSession : IOracleExecutor, IAsyncDisposable
{

    /// <summary>
    /// Confirma la transacción. Si la sesión se libera sin confirmar, se revierte.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea de la confirmación.</returns>
    Task CommitAsync(CancellationToken cancellationToken = default);
}

public interface IOracleExecutor
{

    /// <summary>
    /// Ejecuta la llamada y devuelve salidas y cursores materializados.
    /// </summary>
    /// <param name="call">Llamada validada.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    Task<OracleResult> ExecuteAsync(OracleCallSpec call, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inicia una sesión transaccional. La implementación por defecto delega sin transacción real.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Sesión transaccional.</returns>
    Task<IOracleSession> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IOracleSession>(new DelegatingOracleSession(this));
}

public static class OracleFluent
{

    /// <summary>
    /// Prepara la llamada a un procedimiento.
    /// </summary>
    /// <param name="executor">Ejecutor o sesión.</param>
    /// <param name="name">Nombre completo del procedimiento.</param>
    /// <returns>Llamada fluida.</returns>
    public static OracleCall Procedure(this IOracleExecutor executor, string name) => new(executor, name, false);

    /// <summary>
    /// Prepara la llamada a una función.
    /// </summary>
    /// <param name="executor">Ejecutor o sesión.</param>
    /// <param name="name">Nombre completo de la función.</param>
    /// <returns>Llamada fluida.</returns>
    public static OracleCall Function(this IOracleExecutor executor, string name) => new(executor, name, true);
}

public sealed partial class OracleCall(IOracleExecutor executor, string name, bool function)
{
    private static readonly Regex Identifier = new(
        @"^[A-Za-z][A-Za-z0-9_$#]*(\.[A-Za-z][A-Za-z0-9_$#]*){0,2}$",
        RegexOptions.CultureInvariant);

    private readonly List<ParameterSpec> parameters = [];
    private int timeout = 30;
    private (decimal Code, string CodeName, string MessageName)? expectedStatus;

    /// <summary>
    /// Define el tiempo máximo de ejecución.
    /// </summary>
    /// <param name="seconds">Segundos, mayor que cero.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall Timeout(int seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        timeout = seconds;
        return this;
    }

    /// <summary>
    /// Agrega un parámetro validando nombre, duplicados, tamaño, precisión y dirección.
    /// </summary>
    /// <param name="parameter">Definición del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall Parameter(ParameterSpec parameter)
    {
        if (!Identifier.IsMatch(parameter.Name) || parameter.Name.Contains('.'))
            throw new ArgumentException("Nombre de parámetro inválido.");
        if (parameters.Any(p => p.Name.Equals(parameter.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Parámetro duplicado.");
        if (parameter.Size is <= 0) throw new ArgumentOutOfRangeException(nameof(parameter));
        if (parameter.Type is OracleDbType.Varchar2 or OracleDbType.NVarchar2 or OracleDbType.Char or OracleDbType.NChar
                or OracleDbType.Raw
            && parameter.Direction != ParameterDirection.Input && parameter.Size is null)
            throw new ArgumentException("Un parámetro de texto o RAW de salida requiere Size.");
        if (parameter.Precision is > 38)
            throw new ArgumentOutOfRangeException(nameof(parameter), "La precisión NUMBER debe estar entre 0 y 38.");
        if ((parameter.Precision is not null || parameter.Scale is not null) && parameter.Type != OracleDbType.Decimal)
            throw new ArgumentException("Precision y Scale se aplican a OracleDbType.Decimal (NUMBER).");
        if (parameter.Direction == ParameterDirection.ReturnValue && !function)
            throw new ArgumentException("Solo una función tiene ReturnValue.");
        parameters.Add(parameter);
        return this;
    }

    /// <summary>
    /// Agrega un VARCHAR2 de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor.</param>
    /// <param name="size">Tamaño opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InVarchar2(string name, string? value, int? size = null) =>
        Parameter(new(name, OracleDbType.Varchar2, ParameterDirection.Input, value, size));

    /// <summary>
    /// Agrega un NUMBER de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InNumber(string name, decimal? value, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, OracleDbType.Decimal, ParameterDirection.Input, value, Precision: precision, Scale: scale));

    /// <summary>
    /// Agrega un DATE de entrada.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InDate(string name, DateTime? value) =>
        Parameter(new(name, OracleDbType.Date, ParameterDirection.Input, value));

    /// <summary>
    /// Agrega un SYS_REFCURSOR de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutCursor(string name) => Parameter(new(name, OracleDbType.RefCursor, ParameterDirection.Output));

    /// <summary>
    /// Agrega un NUMBER de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutNumber(string name, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, OracleDbType.Decimal, ParameterDirection.Output, Precision: precision, Scale: scale));

    /// <summary>
    /// Agrega un DATE de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutDate(string name) => Parameter(new(name, OracleDbType.Date, ParameterDirection.Output));

    /// <summary>
    /// Agrega un VARCHAR2 de salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall OutVarchar2(string name, int size) =>
        Parameter(new(name, OracleDbType.Varchar2, ParameterDirection.Output, Size: size));

    /// <summary>
    /// Agrega un NUMBER de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="precision">Precisión opcional.</param>
    /// <param name="scale">Escala opcional.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutNumber(string name, decimal? value, byte? precision = null, byte? scale = null) =>
        Parameter(new(name, OracleDbType.Decimal, ParameterDirection.InputOutput, value, Precision: precision, Scale: scale));

    /// <summary>
    /// Agrega un DATE de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutDate(string name, DateTime? value) =>
        Parameter(new(name, OracleDbType.Date, ParameterDirection.InputOutput, value));

    /// <summary>
    /// Agrega un VARCHAR2 de entrada y salida.
    /// </summary>
    /// <param name="name">Nombre del parámetro.</param>
    /// <param name="value">Valor de entrada.</param>
    /// <param name="size">Tamaño máximo.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall InOutVarchar2(string name, string? value, int size) =>
        Parameter(new(name, OracleDbType.Varchar2, ParameterDirection.InputOutput, value, size));

    /// <summary>
    /// Declara el retorno NUMBER de una función.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnNumber(string name = "return_value") =>
        Parameter(new(name, OracleDbType.Decimal, ParameterDirection.ReturnValue));

    /// <summary>
    /// Declara el retorno VARCHAR2 de una función.
    /// </summary>
    /// <param name="size">Tamaño máximo.</param>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnVarchar2(int size, string name = "return_value") =>
        Parameter(new(name, OracleDbType.Varchar2, ParameterDirection.ReturnValue, Size: size));

    /// <summary>
    /// Declara el retorno DATE de una función.
    /// </summary>
    /// <param name="name">Nombre lógico del retorno.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ReturnDate(string name = "return_value") =>
        Parameter(new(name, OracleDbType.Date, ParameterDirection.ReturnValue));

    /// <summary>
    /// Agrega las salidas estándar de estado: código numérico y mensaje técnico.
    /// </summary>
    /// <param name="code">Nombre del parámetro de código.</param>
    /// <param name="message">Nombre del parámetro de mensaje.</param>
    /// <param name="messageSize">Tamaño máximo del mensaje.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall StandardStatus(string code = "p_onnumerror", string message = "p_ovmsjerror", int messageSize = 4000) =>
        OutNumber(code).OutVarchar2(message, messageSize);

    /// <summary>
    /// Exige que el código de estado devuelto sea el indicado; de lo contrario se lanza
    /// <see cref="OraclePackageException"/>.
    /// </summary>
    /// <param name="code">Código de éxito esperado.</param>
    /// <param name="codeName">Nombre del parámetro de código.</param>
    /// <param name="messageName">Nombre del parámetro de mensaje.</param>
    /// <returns>La misma llamada.</returns>
    public OracleCall ExpectStatus(decimal code, string codeName = "p_onnumerror", string messageName = "p_ovmsjerror")
    {
        expectedStatus = (code, codeName, messageName);
        return this;
    }

    /// <summary>
    /// Valida la llamada y la convierte en una especificación inmutable.
    /// </summary>
    /// <returns>Especificación lista para ejecutar.</returns>
    public OracleCallSpec Build()
    {
        if (!Identifier.IsMatch(name)) throw new ArgumentException("Nombre de package o rutina inválido.");
        if (function && parameters.Count(p => p.Direction == ParameterDirection.ReturnValue) != 1)
            throw new ArgumentException("La función requiere exactamente un retorno explícito.");
        var ordered = parameters.OrderBy(p => p.Direction == ParameterDirection.ReturnValue ? 0 : 1).ToArray();
        return new(name, function, Array.AsReadOnly(ordered), timeout);
    }

    /// <summary>
    /// Ejecuta la llamada y, si se declaró, verifica el código de estado.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    public async Task<OracleResult> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var result = await executor.ExecuteAsync(Build(), cancellationToken);
        if (expectedStatus is { } status) result.EnsureSuccess(status.Code, status.CodeName, status.MessageName);
        return result;
    }

    /// <summary>
    /// Ejecuta la llamada y transforma las filas del cursor indicado.
    /// </summary>
    /// <typeparam name="T">Tipo de cada fila transformada.</typeparam>
    /// <param name="cursor">Nombre del parámetro cursor.</param>
    /// <param name="map">Transformación de cada fila.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Filas transformadas y resultado completo.</returns>
    public async Task<OracleReadResult<T>> ReadAsync<T>(
        string cursor, Func<OracleRow, T> map, CancellationToken cancellationToken = default)
    {
        var result = await ExecuteAsync(cancellationToken);
        return new(result.Cursor(cursor).Select(map).ToArray(), result);
    }
}
