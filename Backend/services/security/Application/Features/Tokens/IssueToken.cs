using System.Security.Cryptography;
using SIR.Application.Common.Messaging;
using SIR.Security.Application.Domain;
using SIR.Security.Application.Ports;
using SIR.SharedKernel.Results;

namespace SIR.Security.Application.Features.Tokens;

public sealed record IssueTokenCommand(string? ClientId, string? ClientSecret, string? ChannelId, string? ClientIp)
    : ICommand<IssuedToken>;

public sealed record IssuedToken(string AccessToken, string TokenType, int ExpiresIn, DateTimeOffset ExpiresAt, string Scope);

internal sealed class IssueTokenHandler(IApiClientStore store, ISecretHasher hasher, ITokenIssuer issuer, TimeProvider time)
    : ICommandHandler<IssueTokenCommand, IssuedToken>
{
    // Material ficticio para igualar el costo PBKDF2 cuando el cliente no existe o está bloqueado.
    private static readonly ClientSecret DummySecret =
        new(0, RandomNumberGenerator.GetBytes(32), RandomNumberGenerator.GetBytes(16), 600_000);

    public static readonly Error InvalidClient =
        Error.Unauthorized(
            ErrorCodes.Unauthorized,
            "client_id o client_secret incorrectos, o el cliente no está habilitado para el canal.");

    /// <summary>
    /// Valida las credenciales y devuelve el token o un error controlado de autenticación.
    /// </summary>
    /// <param name="command">Cliente, secreto, canal y origen de la petición.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Token firmado o error público de credenciales inválidas.</returns>
    public async Task<Result<IssuedToken>> HandleAsync(IssueTokenCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.ClientId) || string.IsNullOrWhiteSpace(command.ClientSecret)
            || string.IsNullOrWhiteSpace(command.ChannelId))
            return InvalidClient;

        var clientId = command.ClientId.Trim();
        var secret = command.ClientSecret;
        var channelId = command.ChannelId.Trim().ToUpperInvariant();
        if (!await store.IsChannelEnabledAsync(channelId, cancellationToken))
        {
            _ = hasher.Verify(secret, DummySecret);
            await store.RegisterAttemptAsync(clientId, null, false, command.ClientIp, cancellationToken);
            return InvalidClient;
        }
        var client = await store.FindAsync(clientId, cancellationToken);
        if (client is null)
        {
            _ = hasher.Verify(secret, DummySecret);
            return InvalidClient;
        }
        if (!client.CanRequestTokens || !client.BelongsTo(channelId))
        {
            _ = hasher.Verify(secret, DummySecret);
            await store.RegisterAttemptAsync(clientId, null, false, command.ClientIp, cancellationToken);
            return InvalidClient;
        }
        var matched = client.Secrets.FirstOrDefault(s => hasher.Verify(secret, s));
        await store.RegisterAttemptAsync(clientId, matched?.SecretId, matched is not null, command.ClientIp, cancellationToken);
        if (matched is null) return InvalidClient;
        var now = time.GetUtcNow();
        var token = issuer.Issue(client, now);
        var expiresIn = (int)Math.Floor((token.ExpiresAt - now).TotalSeconds);
        return Result.Success(new IssuedToken(token.Value, "Bearer", expiresIn, token.ExpiresAt, string.Join(' ', token.Scopes)));
    }
}
