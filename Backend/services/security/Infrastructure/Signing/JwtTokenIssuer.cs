using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SIR.Security.Application.Domain;
using SIR.Security.Application.Ports;

namespace SIR.Security.Infrastructure.Signing;

internal sealed class JwtTokenIssuer(ISigningKeyStore keys, TokenSettings settings) : ITokenIssuer
{
    private static readonly JsonWebTokenHandler Handler = new();

    /// <summary>
    /// Emite un JWT RS256 con identidad, canal, permisos, vigencia y clave de firma identificada por kid.
    /// </summary>
    /// <param name="client">Cliente previamente autenticado.</param>
    /// <param name="now">Instante UTC utilizado para calcular emisión y expiración.</param>
    /// <returns>JWT firmado con la expiración y los permisos incluidos.</returns>
    public AccessToken Issue(ApiClient client, DateTimeOffset now)
    {
        var expires = now.AddMinutes(client.EffectiveTtlMinutes);
        var scopes = client.Scopes
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = client.ClientId,
            ["client_id"] = client.ClientId,
            ["channel"] = client.ChannelId,
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
        };
        if (scopes.Count > 0) claims["scope"] = string.Join(' ', scopes);

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(keys.Active, SecurityAlgorithms.RsaSha256),
        });
        return new AccessToken(token, expires, scopes);
    }
}
