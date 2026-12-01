using Microsoft.AspNetCore.Http;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Context;

namespace SIR.ServiceDefaults.Http;

internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    private HttpContext? Context => accessor.HttpContext;

    public string CorrelationId => Context is null ? Guid.NewGuid().ToString() : Http.CorrelationId.Get(Context);

    public string? ChannelId => Header(StandardHeaders.ChannelId);

    public string? UserId => Header(StandardHeaders.UserId);

    public string? ClientId => Context?.User.FindFirst(SIRSecurity.ClientIdClaim)?.Value;

    public string? AccessToken =>
        Header("Authorization") is { } value && value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? value["Bearer ".Length..].Trim()
            : null;

    /// <summary>
    /// Lee un header y lo normaliza a nulo cuando está vacío.
    /// </summary>
    /// <param name="name">Nombre del header.</param>
    /// <returns>Valor sin espacios o nulo.</returns>
    private string? Header(string name)
    {
        var value = Context?.Request.Headers[name].ToString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
