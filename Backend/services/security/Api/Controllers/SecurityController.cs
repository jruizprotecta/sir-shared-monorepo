using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIR.Application.Common.Messaging;
using SIR.Security.Api.Contracts;
using SIR.Security.Application.Features.Tokens;
using SIR.ServiceDefaults.Api;

namespace SIR.Security.Api.Controllers;

[AllowAnonymous]
[Route("v1/security")]
public sealed class SecurityController(ICommandHandler<IssueTokenCommand, IssuedToken> handler) : ApiControllerBase
{

    /// <summary>
    /// Valida las credenciales del cliente y emite un JWT con sus permisos.
    /// </summary>
    /// <param name="request">Credenciales recibidas mediante JSON.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud.</param>
    /// <returns>Token dentro de data o 401 con notificaciones.</returns>
    [HttpPost("tokens", Name = "issueAccessToken")]
    [RequestSizeLimit(4_096)]
    [ProducesResponseType<ItemEnvelope<TokenResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> IssueAsync([FromBody] TokenRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        var result = await handler.HandleAsync(new IssueTokenCommand(request.ClientId, request.ClientSecret,
            Request.Headers["X-Channel-ID"], HttpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken);
        return Match(result, token =>
            OkItem(new TokenResponse(token.AccessToken, token.TokenType, token.ExpiresIn, token.ExpiresAt, token.Scope)));
    }
}
