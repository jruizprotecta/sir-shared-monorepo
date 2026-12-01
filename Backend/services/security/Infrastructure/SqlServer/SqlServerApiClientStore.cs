using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using SIR.Security.Application.Domain;
using SIR.Security.Application.Ports;
using SIR.SharedKernel.Exceptions;

namespace SIR.Security.Infrastructure.SqlServer;

internal sealed record SqlServerSettings(string? ConnectionString);

internal sealed class SqlServerApiClientStore(SqlServerSettings settings, ILogger<SqlServerApiClientStore> logger) : IApiClientStore
{
    private const string Dependency = "SqlServer:SecurityDb";
    private const int ProcedureNotFound = 2812;

    /// <summary>
    /// Comprueba que el canal exista y esté habilitado.
    /// </summary>
    /// <param name="channelId">Canal normalizado.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Verdadero si el canal está habilitado.</returns>
    public async Task<bool> IsChannelEnabledAsync(string channelId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = Procedure(connection, "dbo.sp_validate_api_channel");
        command.Parameters.Add(new SqlParameter("@channel_id", SqlDbType.VarChar, 20) { Value = channelId });
        var exists = command.Parameters.Add(new SqlParameter("@exists", SqlDbType.Int) { Direction = ParameterDirection.Output });
        var enabled = command.Parameters.Add(new SqlParameter("@enabled", SqlDbType.Int) { Direction = ParameterDirection.Output });

        await command.ExecuteNonQueryAsync(cancellationToken);
        return IsOne(exists.Value) && IsOne(enabled.Value);
    }

    /// <summary>
    /// Obtiene el cliente con sus secretos vigentes, permisos y estado de bloqueo.
    /// </summary>
    /// <param name="clientId">Identificador público del cliente.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Cliente o nulo si no existe.</returns>
    public async Task<ApiClient?> FindAsync(string clientId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        string channel;
        int ttl;
        bool clientEnabled, channelEnabled, locked;
        var secrets = new List<ClientSecret>();

        await using (var command = Procedure(connection, "dbo.sp_get_api_client_auth"))
        {
            command.Parameters.Add(new SqlParameter("@client_id", SqlDbType.VarChar, 50) { Value = clientId });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken)) return null;

            channel = Convert.ToString(reader["CHANNEL_ID"]) ?? "";
            ttl = reader["ACCESS_TOKEN_TTL_MIN"] is DBNull ? ApiClient.DefaultTtlMinutes : Convert.ToInt32(reader["ACCESS_TOKEN_TTL_MIN"]);
            clientEnabled = IsOne(reader["CLIENT_ENABLED"]);
            channelEnabled = IsOne(reader["CHANNEL_ENABLED"]);
            locked = IsOne(reader["IS_LOCKED"]);

            if (await reader.NextResultAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    secrets.Add(new ClientSecret(
                        Convert.ToInt64(reader["SECRET_ID"]),
                        (byte[])reader["SECRET_HASH"],
                        (byte[])reader["SECRET_SALT"],
                        Convert.ToInt32(reader["HASH_ITERATIONS"])));
                }
            }
        }

        return new ApiClient
        {
            ClientId = clientId,
            ChannelId = channel,
            AccessTokenTtlMinutes = ttl,
            Enabled = clientEnabled,
            ChannelEnabled = channelEnabled,
            IsLocked = locked,
            Secrets = secrets,
            Scopes = await ScopesAsync(connection, clientId, cancellationToken),
        };
    }

    /// <summary>
    /// Registra el intento; la base reinicia el contador en éxito y bloquea según su umbral en fallo.
    /// </summary>
    /// <param name="clientId">Cliente que intentó autenticarse.</param>
    /// <param name="secretId">Secreto validado o nulo.</param>
    /// <param name="success">Indica si las credenciales fueron válidas.</param>
    /// <param name="clientIp">Dirección de origen.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea del registro.</returns>
    public async Task RegisterAttemptAsync(string clientId, long? secretId, bool success, string? clientIp,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = Procedure(connection, "dbo.sp_register_api_client_auth");
        command.Parameters.Add(new SqlParameter("@client_id", SqlDbType.VarChar, 50) { Value = clientId });
        command.Parameters.Add(new SqlParameter("@secret_id", SqlDbType.BigInt) { Value = (object?)secretId ?? DBNull.Value });
        command.Parameters.Add(new SqlParameter("@success", SqlDbType.Bit) { Value = success });
        command.Parameters.Add(new SqlParameter("@client_ip", SqlDbType.VarChar, 45) { Value = (object?)clientIp ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Obtiene los permisos del cliente; si el procedimiento aún no existe, el token se emite sin permisos.
    /// </summary>
    /// <param name="connection">Conexión abierta.</param>
    /// <param name="clientId">Identificador del cliente.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Permisos asignados.</returns>
    private async Task<IReadOnlyList<string>> ScopesAsync(SqlConnection connection, string clientId, CancellationToken cancellationToken)
    {
        try
        {
            await using var command = Procedure(connection, "dbo.sp_get_api_client_scopes");
            command.Parameters.Add(new SqlParameter("@client_id", SqlDbType.VarChar, 50) { Value = clientId });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var scopes = new List<string>();
            while (await reader.ReadAsync(cancellationToken))
                scopes.Add(Convert.ToString(reader["SCOPE"])!.Trim());
            return scopes;
        }
        catch (SqlException exception) when (exception.Number == ProcedureNotFound)
        {

            // database/005 aún no ejecutado: el token sale sin permisos y las APIs responderán 403.
            logger.LogError("Falta dbo.sp_get_api_client_scopes (ejecutar database/005_create_api_client_scope.sql). Token sin permisos.");
            return [];
        }
    }

    /// <summary>
    /// Abre una conexión o informa la dependencia como no disponible.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Conexión abierta.</returns>
    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
            throw new DependencyUnavailableException(
                Dependency, "Falta ConnectionStrings:SecurityDb (User Secrets o variable de entorno).");

        var connection = new SqlConnection(settings.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch (SqlException exception)
        {
            await connection.DisposeAsync();
            throw new DependencyUnavailableException(Dependency, $"SQL Server {exception.Number}", exception);
        }
        catch
        {

            // OpenAsync puede cancelarse antes de entregar la conexión al llamador.
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Crea el comando de un procedimiento almacenado.
    /// </summary>
    /// <param name="connection">Conexión abierta.</param>
    /// <param name="name">Nombre del procedimiento.</param>
    /// <returns>Comando configurado.</returns>
    private static SqlCommand Procedure(SqlConnection connection, string name) =>
        new(name, connection) { CommandType = CommandType.StoredProcedure, CommandTimeout = 15 };

    /// <summary>
    /// Indica si el valor equivale a 1.
    /// </summary>
    /// <param name="value">Valor leído de la base.</param>
    /// <returns>Verdadero si es 1.</returns>
    private static bool IsOne(object? value) => value is not null and not DBNull && Convert.ToInt32(value) == 1;
}
