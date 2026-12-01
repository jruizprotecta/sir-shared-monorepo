using System.Data;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using SIR.SharedKernel.Exceptions;

namespace SIR.Data.Oracle;

public sealed record OracleConnectionOptions(string ConnectionString, int MaxCursorRows = 10000);

public sealed class OracleExecutor(OracleConnectionOptions options) : IOracleExecutor
{
    private const string Dependency = "Oracle";

    /// <summary>
    /// Comprueba la conectividad con <c>SELECT 1 FROM dual</c>.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Verdadero si la base de datos responde.</returns>
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new OracleConnection(options.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1 FROM dual";
            command.CommandTimeout = 2;
            return Convert.ToDecimal(await command.ExecuteScalarAsync(cancellationToken)) == 1;
        }
        catch (OracleException)
        {
            return false;
        }
    }

    /// <summary>
    /// Ejecuta la llamada en una conexión propia del pool.
    /// </summary>
    /// <param name="call">Llamada validada.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    public async Task<OracleResult> ExecuteAsync(OracleCallSpec call, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await ExecuteOnConnectionAsync(connection, null, call, options.MaxCursorRows, cancellationToken);
    }

    /// <summary>
    /// Abre una conexión con transacción para varias llamadas.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Sesión transaccional.</returns>
    public async Task<OracleSession> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        var connection = await OpenConnectionAsync(cancellationToken);
        try
        {
            var transaction = (OracleTransaction)await connection.BeginTransactionAsync(cancellationToken);
            return new(connection, transaction, options.MaxCursorRows);
        }
        catch (OracleException exception)
        {
            await connection.DisposeAsync();
            throw TranslateDependencyFailure(exception, openingConnection: true, cancellationToken);
        }
        catch (TimeoutException exception)
        {
            await connection.DisposeAsync();
            throw new DependencyTimeoutException(Dependency, "Tiempo de espera agotado al iniciar transacción.", exception);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Implementación del puerto que inicia una sesión transaccional real.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Sesión transaccional.</returns>
    async Task<IOracleSession> IOracleExecutor.BeginTransactionAsync(CancellationToken cancellationToken)
        => await BeginTransactionAsync(cancellationToken);

    /// <summary>
    /// Abre una conexión del pool y traduce fallos de conectividad o espera a excepciones de dependencia.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Conexión abierta lista para usar.</returns>
    private async Task<OracleConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new OracleConnection(options.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch (OracleException exception)
        {
            await connection.DisposeAsync();
            throw TranslateDependencyFailure(exception, openingConnection: true, cancellationToken);
        }
        catch (TimeoutException exception)
        {
            await connection.DisposeAsync();
            throw new DependencyTimeoutException(Dependency, "Tiempo de espera agotado al abrir conexión.", exception);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Ejecuta la llamada sobre una conexión abierta y materializa salidas y cursores.
    /// </summary>
    /// <param name="connection">Conexión abierta.</param>
    /// <param name="transaction">Transacción activa o nula.</param>
    /// <param name="call">Llamada validada.</param>
    /// <param name="maxRows">Máximo de filas a materializar.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    internal static async Task<OracleResult> ExecuteOnConnectionAsync(OracleConnection connection, OracleTransaction? transaction,
        OracleCallSpec call, int maxRows, CancellationToken cancellationToken)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandType = CommandType.StoredProcedure;
            command.CommandText = call.Name;
            command.BindByName = true;
            command.CommandTimeout = call.TimeoutSeconds;
            if (transaction is not null) command.Transaction = transaction;
            foreach (var spec in call.Parameters)
            {
                var parameter = new OracleParameter(spec.Name, spec.Type) { Direction = spec.Direction };
                if (spec.Size is { } size) parameter.Size = size;
                if (spec.Precision is { } precision) parameter.Precision = precision;
                if (spec.Scale is { } scale) parameter.Scale = scale;
                if (spec.Direction is ParameterDirection.Input or ParameterDirection.InputOutput) parameter.Value = spec.Value ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }
            await command.ExecuteNonQueryAsync(cancellationToken);

            var cursors = new Dictionary<string, IReadOnlyList<OracleRow>>(StringComparer.OrdinalIgnoreCase);
            var outputs = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            var totalRows = 0;
            foreach (OracleParameter parameter in command.Parameters)
            {
                if (parameter.Direction == ParameterDirection.Input) continue;
                if (parameter.OracleDbType != OracleDbType.RefCursor)
                {
                    outputs.Add(parameter.ParameterName, Normalize(parameter.Value));
                    continue;
                }

                // Un error de negocio puede dejar el cursor sin abrir: se conserva ausente y el repositorio evalúa primero
                // las salidas de estado; Cursor() falla si hubo éxito sin cursor.
                if (parameter.Value is not OracleRefCursor cursor || cursor.IsNull) continue;
                using (cursor)
                {
                    await using var reader = cursor.GetDataReader();
                    var rows = new List<OracleRow>();
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        if (++totalRows > maxRows)
                            throw new InvalidDataException("El resultado excede el límite configurado. Se requiere paginación en BD.");
                        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                        for (var i = 0; i < reader.FieldCount; i++)
                        {
                            var value = reader.IsDBNull(i) ? null : Normalize(reader.GetOracleValue(i));
                            if (!values.TryAdd(reader.GetName(i), value))
                                throw new InvalidDataException("El cursor contiene aliases duplicados.");
                        }
                        rows.Add(new OracleRow(values));
                    }
                    cursors.Add(parameter.ParameterName, rows.AsReadOnly());
                }
            }
            return new(outputs, cursors);
        }
        catch (OracleException exception)
        {
            var translated = TryTranslateDependencyFailure(exception, openingConnection: false, cancellationToken);
            if (translated is not null) throw translated;
            throw;
        }
        catch (TimeoutException exception)
        {
            throw new DependencyTimeoutException(Dependency, "Tiempo de espera agotado al ejecutar rutina.", exception);
        }
    }

    /// <summary>
    /// Traduce un fallo de conectividad o espera de Oracle; lanza cancelación si el cliente abortó la petición.
    /// </summary>
    /// <param name="exception">Excepción del proveedor ODP.NET.</param>
    /// <param name="openingConnection">Indica si el fallo ocurrió al abrir la conexión o transacción.</param>
    /// <param name="cancellationToken">Señal de cancelación de la petición.</param>
    /// <returns>Excepción de dependencia lista para lanzar.</returns>
    private static Exception TranslateDependencyFailure(
        OracleException exception, bool openingConnection, CancellationToken cancellationToken) =>
        TryTranslateDependencyFailure(exception, openingConnection, cancellationToken)
        ?? new DependencyUnavailableException(Dependency, $"ORA-{exception.Number:D5}", exception);

    /// <summary>
    /// Clasifica códigos ODP.NET de espera (504) o conectividad (503); los errores SQL/PLSQL devuelven nulo.
    /// </summary>
    /// <param name="exception">Excepción del proveedor ODP.NET.</param>
    /// <param name="openingConnection">Indica si el fallo ocurrió al abrir la conexión o transacción.</param>
    /// <param name="cancellationToken">Señal de cancelación de la petición.</param>
    /// <returns>Excepción de dependencia o nulo si es un fallo de ejecución SQL/PLSQL.</returns>
    private static Exception? TryTranslateDependencyFailure(
        OracleException exception, bool openingConnection, CancellationToken cancellationToken)
    {
        if (exception.Number == 1013 && cancellationToken.IsCancellationRequested)
            return new OperationCanceledException("Operación Oracle cancelada por el cliente.", exception, cancellationToken);

        if (exception.Number is 1013 or 12170 or 50201)
            return new DependencyTimeoutException(Dependency, $"ORA-{exception.Number:D5}", exception);

        if (openingConnection || IsConnectivityFailure(exception.Number))
            return new DependencyUnavailableException(Dependency, $"ORA-{exception.Number:D5}", exception);

        return null;
    }

    /// <summary>
    /// Indica si el código ORA corresponde a pérdida de conexión, listener o instancia no disponible.
    /// </summary>
    /// <param name="number">Número de error Oracle.</param>
    /// <returns>Verdadero si el fallo es de disponibilidad o conectividad.</returns>
    private static bool IsConnectivityFailure(int number) => number is
        1033 or 1034 or 1089 or 1090 or 1092 or
        3113 or 3114 or 3135 or 3150 or
        12154 or 12514 or 12528 or 12537 or 12541 or 12545 or 12571 ||
        number is >= 50000 and <= 50999;

    /// <summary>
    /// Convierte los tipos del proveedor en tipos .NET; los montos nunca se convierten a double.
    /// </summary>
    /// <param name="value">Valor del proveedor.</param>
    /// <returns>Valor .NET o nulo.</returns>
    public static object? Normalize(object? value) => value switch
    {
        null or DBNull => null,
        INullable nullable when nullable.IsNull => null,
        OracleDecimal number => number.Value,
        OracleString text => text.Value,
        OracleDate date => date.Value,
        OracleTimeStamp timestamp => timestamp.Value,
        OracleTimeStampTZ timestamp => new DateTimeOffset(
            DateTime.SpecifyKind(timestamp.Value, DateTimeKind.Unspecified), timestamp.GetTimeZoneOffset()),
        OracleIntervalDS interval => interval.Value,
        OracleBinary binary => binary.Value,
        OracleClob clob => ReadClob(clob),
        OracleBlob blob => ReadBlob(blob),
        _ => value,
    };

    /// <summary>
    /// Lee y libera un CLOB.
    /// </summary>
    /// <param name="clob">CLOB del proveedor.</param>
    /// <returns>Texto completo.</returns>
    private static string ReadClob(OracleClob clob)
    {
        using (clob) return clob.Value;
    }

    /// <summary>
    /// Lee y libera un BLOB.
    /// </summary>
    /// <param name="blob">BLOB del proveedor.</param>
    /// <returns>Contenido binario completo.</returns>
    private static byte[] ReadBlob(OracleBlob blob)
    {
        using (blob) return blob.Value;
    }
}

public sealed class OracleSession(OracleConnection connection, OracleTransaction transaction, int maxRows) : IOracleSession
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool completed;
    private bool disposed;

    /// <summary>
    /// Ejecuta la llamada dentro de la transacción, de una en una.
    /// </summary>
    /// <param name="call">Llamada validada.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    public async Task<OracleResult> ExecuteAsync(OracleCallSpec call, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (completed) throw new InvalidOperationException("La transacción ya finalizó.");
            return await OracleExecutor.ExecuteOnConnectionAsync(connection, transaction, call, maxRows, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Confirma la transacción.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea de la confirmación.</returns>
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (completed) throw new InvalidOperationException("La transacción ya finalizó.");
            await transaction.CommitAsync(cancellationToken);
            completed = true;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Revierte si no se confirmó y libera la transacción y la conexión.
    /// </summary>
    /// <returns>Tarea de la liberación.</returns>
    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (disposed) return;
            disposed = true;
            try
            {
                if (!completed) await transaction.RollbackAsync();
            }
            finally
            {
                completed = true;

                // La conexión se libera incluso si falla la liberación de la transacción.
                try
                {
                    await transaction.DisposeAsync();
                }
                finally
                {
                    await connection.DisposeAsync();
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }
}

public sealed class DelegatingOracleSession(IOracleExecutor inner, Action? onRollback = null) : IOracleSession
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool completed;
    private bool disposed;

    public bool Committed { get; private set; }

    public bool RolledBack { get; private set; }

    /// <summary>
    /// Ejecuta la llamada en el ejecutor interno.
    /// </summary>
    /// <param name="call">Llamada validada.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado de la ejecución.</returns>
    public async Task<OracleResult> ExecuteAsync(OracleCallSpec call, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (completed) throw new InvalidOperationException("La transacción ya finalizó.");
            return await inner.ExecuteAsync(call, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Marca la sesión como confirmada.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea completada.</returns>
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (completed) throw new InvalidOperationException("La transacción ya finalizó.");
            completed = true;
            Committed = true;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Ejecuta la acción de reversión si la sesión no se confirmó.
    /// </summary>
    /// <returns>Tarea de la liberación.</returns>
    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (disposed) return;
            disposed = true;
            if (!completed)
            {
                completed = true;
                RolledBack = true;
                onRollback?.Invoke();
            }
        }
        finally
        {
            gate.Release();
        }
    }
}
