using SIR.Security.Application.Domain;
using SIR.Security.Application.Ports;
using SIR.Security.Infrastructure.Crypto;

namespace SIR.Security.Infrastructure.InMemory;

internal sealed class InMemoryApiClientStore : IApiClientStore
{
    private readonly object gate = new();
    private readonly DevelopmentClientOptions options;
    private readonly ClientSecret storedSecret;
    private readonly TimeProvider time;
    private int failedAttempts;
    private DateTimeOffset lockedUntil;

    /// <summary>
    /// Deriva el secreto configurado y conserva únicamente su hash en el almacén de clientes.
    /// </summary>
    /// <param name="options">Datos del cliente obtenidos de configuración local.</param>
    /// <param name="time">Reloj utilizado para controlar el bloqueo.</param>
    public InMemoryApiClientStore(DevelopmentClientOptions options, TimeProvider time)
    {
        this.options = options;
        this.time = time;
        var salt = Pbkdf2.GenerateSalt();
        storedSecret = new ClientSecret(1, Pbkdf2.Hash(options.ClientSecret, salt, Pbkdf2.DefaultIterations),
            salt, Pbkdf2.DefaultIterations);
        options.ClientSecret = "";
    }

    /// <summary>
    /// Comprueba que el canal solicitado corresponde al cliente configurado.
    /// </summary>
    /// <param name="channelId">Canal de la solicitud.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Verdadero cuando el canal está habilitado.</returns>
    public Task<bool> IsChannelEnabledAsync(string channelId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(string.Equals(channelId, options.ChannelId, StringComparison.Ordinal));
    }

    /// <summary>
    /// Obtiene una instantánea del cliente y de su estado de bloqueo.
    /// </summary>
    /// <param name="clientId">Identificador público del cliente.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Cliente configurado o nulo si no existe.</returns>
    public Task<ApiClient?> FindAsync(string clientId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (clientId != options.ClientId) return Task.FromResult<ApiClient?>(null);
            return Task.FromResult<ApiClient?>(new ApiClient
            {
                ClientId = options.ClientId,
                ChannelId = options.ChannelId,
                AccessTokenTtlMinutes = options.AccessTokenTtlMinutes,
                Enabled = true,
                ChannelEnabled = true,
                IsLocked = lockedUntil > time.GetUtcNow(),
                Secrets = [storedSecret],
                Scopes = options.Scopes,
            });
        }
    }

    /// <summary>
    /// Actualiza el contador de intentos sin persistencia externa ni registro del secreto.
    /// </summary>
    /// <param name="clientId">Cliente que solicita el token.</param>
    /// <param name="secretId">Identificador del secreto validado, cuando corresponde.</param>
    /// <param name="success">Indica si las credenciales fueron válidas.</param>
    /// <param name="clientIp">Dirección informativa; esta implementación local no persiste auditoría.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea completada tras actualizar el estado local.</returns>
    public Task RegisterAttemptAsync(string clientId, long? secretId, bool success, string? clientIp,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (clientId != options.ClientId || lockedUntil > time.GetUtcNow()) return Task.CompletedTask;
            if (success)
            {
                failedAttempts = 0;
                lockedUntil = default;
            }
            else if (++failedAttempts >= 5)
            {
                lockedUntil = time.GetUtcNow().AddMinutes(15);
                failedAttempts = 0;
            }
        }
        return Task.CompletedTask;
    }
}
