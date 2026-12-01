using Microsoft.AspNetCore.Http;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Http;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Errors;

public static class NotificationFactory
{

    /// <summary>
    /// Obtiene el estado HTTP correspondiente a la clasificación del error.
    /// </summary>
    /// <param name="type">Clasificación del error.</param>
    /// <returns>Código de estado HTTP.</returns>
    public static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>
    /// Obtiene la categoría pública del estado HTTP.
    /// </summary>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <returns>Categoría en mayúsculas.</returns>
    public static string CategoryFor(int statusCode) => statusCode switch
    {
        400 => "BAD REQUEST",
        401 => "UNAUTHORIZED",
        403 => "FORBIDDEN",
        404 => "NOT FOUND",
        409 => "CONFLICT",
        415 => "UNSUPPORTED MEDIA TYPE",
        422 => "UNPROCESSABLE ENTITY",
        503 => "SERVICE UNAVAILABLE",
        504 => "GATEWAY TIMEOUT",
        _ => "INTERNAL SERVER ERROR",
    };

    /// <summary>
    /// Obtiene la acción sugerida al consumidor para el estado HTTP.
    /// </summary>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <returns>Acción recomendada.</returns>
    public static string ActionFor(int statusCode) => statusCode switch
    {
        400 or 415 => "Corrija los datos enviados y reintente.",
        401 => "Solicite un token en POST /v1/security/tokens y envíelo en el header Authorization: Bearer.",
        403 => "Solicite a Seguridad que asigne el permiso requerido a su client_id y verifique el canal.",
        404 => "Verifique los identificadores enviados.",
        409 or 422 => "Revise el estado del recurso antes de reintentar.",
        503 => "Reintente en unos minutos. Si persiste, comuníquese con soporte.",
        504 => "Reintente la operación. Si persiste, comuníquese con soporte.",
        _ => "Comuníquese con soporte indicando el X-Correlation-ID.",
    };

    /// <summary>
    /// Crea una notificación con categoría, acción, fecha, correlación y severidad.
    /// </summary>
    /// <param name="context">Contexto que contiene el identificador de correlación.</param>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Notificación lista para serializar.</returns>
    public static Notification Create(HttpContext context, int statusCode, string code, string message) =>
        new(CategoryFor(statusCode), code, message, ActionFor(statusCode), DateTimeOffset.UtcNow,
            CorrelationId.Get(context), ErrorCodes.IsValid(code) ? code[..1] : "E");

    /// <summary>
    /// Crea un sobre con una única notificación.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Sobre de notificaciones.</returns>
    public static NotificationEnvelope Envelope(HttpContext context, int statusCode, string code, string message) =>
        new([Create(context, statusCode, code, message)]);

    /// <summary>
    /// Crea el sobre correspondiente a un error controlado.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="error">Error del caso de uso.</param>
    /// <returns>Sobre de notificaciones.</returns>
    public static NotificationEnvelope Envelope(HttpContext context, Error error) =>
        Envelope(context, StatusCodeFor(error.Type), error.Code, error.Message);

    /// <summary>
    /// Escribe una respuesta de error con el estado y el sobre de notificaciones.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Tarea de escritura de la respuesta.</returns>
    public static Task WriteAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(
            Envelope(context, statusCode, code, message), Hosting.SIRJson.Options, context.RequestAborted);
    }

    /// <summary>
    /// Escribe una respuesta de error con varias notificaciones.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="statusCode">Código de estado HTTP.</param>
    /// <param name="envelope">Sobre de notificaciones.</param>
    /// <returns>Tarea de escritura de la respuesta.</returns>
    public static Task WriteAsync(HttpContext context, int statusCode, NotificationEnvelope envelope)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(envelope, Hosting.SIRJson.Options, context.RequestAborted);
    }
}
