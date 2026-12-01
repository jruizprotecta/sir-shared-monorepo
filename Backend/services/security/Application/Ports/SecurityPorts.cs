using SIR.Security.Application.Domain;

namespace SIR.Security.Application.Ports;

public interface IApiClientStore
{

    /// <summary>
    /// Comprueba si el canal está habilitado para solicitar tokens.
    /// </summary>
    /// <param name="channelId">Identificador del canal normalizado.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Verdadero si el canal está habilitado.</returns>
    Task<bool> IsChannelEnabledAsync(string channelId, CancellationToken cancellationToken);

    /// <summary>
    /// Obtiene el cliente con sus secretos derivados, permisos y estado de bloqueo.
    /// </summary>
    /// <param name="clientId">Identificador público del cliente.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Cliente encontrado o nulo si no existe.</returns>
    Task<ApiClient?> FindAsync(string clientId, CancellationToken cancellationToken);

    /// <summary>
    /// Registra un intento según las reglas de bloqueo del proveedor.
    /// </summary>
    /// <param name="clientId">Cliente que intentó autenticarse.</param>
    /// <param name="secretId">Secreto validado o nulo si la validación falló.</param>
    /// <param name="success">Indica si se validaron las credenciales.</param>
    /// <param name="clientIp">Dirección de origen disponible para auditoría.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Tarea que finaliza tras registrar el intento.</returns>
    Task RegisterAttemptAsync(string clientId, long? secretId, bool success, string? clientIp,
        CancellationToken cancellationToken);
}

public interface ISecretHasher
{

    /// <summary>
    /// Verifica el secreto sin devolver ni registrar sus datos sensibles.
    /// </summary>
    /// <param name="secret">Secreto recibido en la petición de autenticación.</param>
    /// <param name="stored">Hash, salt e iteraciones vigentes del cliente.</param>
    /// <returns>Verdadero si la derivación coincide.</returns>
    bool Verify(string secret, ClientSecret stored);
}

public interface ITokenIssuer
{

    /// <summary>
    /// Firma un token con los permisos y vigencia del cliente.
    /// </summary>
    /// <param name="client">Cliente autenticado.</param>
    /// <param name="now">Instante UTC de emisión.</param>
    /// <returns>Token firmado, expiración y permisos incluidos.</returns>
    AccessToken Issue(ApiClient client, DateTimeOffset now);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt, IReadOnlyList<string> Scopes);

public interface IPublicKeySet
{

    /// <summary>
    /// Obtiene las claves públicas vigentes sin exponer material privado.
    /// </summary>
    /// <returns>Claves públicas del emisor.</returns>
    IReadOnlyList<PublicSigningKey> GetPublicKeys();
}

public sealed record PublicSigningKey(string KeyId, string Modulus, string Exponent);

public sealed class TokenSettings
{
    public required string Issuer { get; init; }

    public required string Audience { get; init; }
}
