using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIR.Security.Application.Ports;
using SIR.ServiceDefaults.Http;

namespace SIR.Security.Api.Controllers;

[ApiController]
[AllowAnonymous]
[SkipStandardHeaders]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DiscoveryController(TokenSettings settings, IPublicKeySet keys) : ControllerBase
{

    /// <summary>
    /// Publica los metadatos necesarios para localizar las claves que validan los JWT.
    /// </summary>
    /// <returns>Documento de discovery del emisor.</returns>
    [HttpGet("/.well-known/openid-configuration")]
    public IActionResult Configuration() => Ok(new
    {
        issuer = settings.Issuer,
        jwks_uri = settings.Issuer + "/.well-known/jwks.json",
        token_endpoint = settings.Issuer + "/v1/security/tokens",
        grant_types_supported = new[] { "client_credentials" },
        token_endpoint_auth_methods_supported = new[] { "client_secret_post" },
        id_token_signing_alg_values_supported = new[] { "RS256" },
    });

    /// <summary>
    /// Publica únicamente módulo, exponente e identificador de cada clave RSA vigente.
    /// </summary>
    /// <returns>Conjunto de claves públicas JWK.</returns>
    [HttpGet("/.well-known/jwks.json")]
    public IActionResult PublicKeys() => Ok(new
    {
        keys = keys.GetPublicKeys().Select(key => new
        {
            kty = "RSA",
            use = "sig",
            alg = "RS256",
            kid = key.KeyId,
            n = key.Modulus,
            e = key.Exponent,
        }),
    });
}
