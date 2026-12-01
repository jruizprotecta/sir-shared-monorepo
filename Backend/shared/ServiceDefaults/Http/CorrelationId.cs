using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SIR.ServiceDefaults.Http;

public static class CorrelationId
{

    /// <summary>
    /// Obtiene el identificador de correlación de la petición.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <returns>Identificador de correlación.</returns>
    public static string Get(HttpContext context)
    {
        var value = context.Request.Headers[StandardHeaders.CorrelationId].ToString();
        return string.IsNullOrWhiteSpace(value) ? context.TraceIdentifier : value.Trim();
    }
}

internal sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{

    /// <summary>
    /// Procesa la petición dentro del alcance de log de su correlación.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <returns>Tarea del resto del pipeline.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        if (string.IsNullOrWhiteSpace(context.Request.Headers[StandardHeaders.CorrelationId]))
            context.Request.Headers[StandardHeaders.CorrelationId] = Guid.NewGuid().ToString();

        var correlationId = CorrelationId.Get(context);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[StandardHeaders.CorrelationId] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
