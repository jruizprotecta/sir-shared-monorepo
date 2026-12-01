using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SIR.Security.Infrastructure.SqlServer;

internal sealed class SecurityDatabaseHealthCheck(SqlServerSettings settings) : IHealthCheck
{

    /// <summary>
    /// Ejecuta <c>SELECT 1</c> con un tiempo máximo de dos segundos.
    /// </summary>
    /// <param name="context">Contexto de la comprobación.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Saludable o no saludable sin detalles técnicos.</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(settings.ConnectionString) { ConnectTimeout = 2 };
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand("SELECT 1", connection) { CommandTimeout = 2 };
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("SecurityDb no disponible.");
        }
    }
}
