using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SIR.SharedKernel.Exceptions;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Errors;

internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{

    /// <summary>
    /// Escribe la respuesta de error correspondiente a la excepción.
    /// </summary>
    /// <param name="httpContext">Contexto de la petición fallida.</param>
    /// <param name="exception">Excepción no controlada.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Verdadero porque la excepción siempre queda atendida.</returns>
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Petición cancelada por el cliente.");
            return true;
        }

        var (status, code, message) = exception switch
        {
            DependencyUnavailableException e => (StatusCodes.Status503ServiceUnavailable, ErrorCodes.DependencyUnavailable,
                $"El servicio dependiente no está disponible ({e.Dependency})."),
            DependencyTimeoutException e => (StatusCodes.Status504GatewayTimeout, ErrorCodes.DependencyTimeout,
                $"El servicio dependiente no respondió a tiempo ({e.Dependency})."),
            BadHttpRequestException or JsonException => (StatusCodes.Status400BadRequest, ErrorCodes.BadRequest,
                "La petición no cumple el contrato."),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, Error.GenericFailureMessage),
        };

        if (status >= 500) logger.LogError(exception, "Error no controlado. Estado {Status}", status);
        else logger.LogWarning("Petición inválida ({Type}). Estado {Status}", exception.GetType().Name, status);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            NotificationFactory.Envelope(httpContext, status, code, message), Hosting.SIRJson.Options, cancellationToken);
        return true;
    }
}
