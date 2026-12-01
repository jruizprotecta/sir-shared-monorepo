using Microsoft.AspNetCore.Http;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Errors;
using SIR.ServiceDefaults.Hosting;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Http;

public static class StandardHeadersValidator
{

    /// <summary>
    /// Valida X-Correlation-ID, X-Channel-ID y, en comandos, X-User-ID. Con un usuario autenticado, exige además
    /// que el canal coincida con el del token y que X-User-ID coincida con el usuario técnico del cliente.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="options">Canales permitidos.</param>
    /// <param name="security">Opciones de seguridad con los usuarios de auditoría.</param>
    /// <param name="requiresUserId">Verdadero si la operación es un comando auditado.</param>
    /// <returns>Estado HTTP y sobre de notificaciones, o nulo si la petición es válida.</returns>
    public static (int StatusCode, NotificationEnvelope Envelope)? Validate(
        HttpContext context, SIROptions options, SecurityOptions security, bool requiresUserId)
    {
        var headers = context.Request.Headers;
        var notifications = new List<Notification>();

        if (!Guid.TryParse(headers[StandardHeaders.CorrelationId].ToString(), out _))
            notifications.Add(Invalid(context, StandardHeaders.CorrelationId, "debe ser un UUID (si no se envía, se genera uno)."));

        var channel = headers[StandardHeaders.ChannelId].ToString().Trim();
        if (!options.AllowedChannels.Contains(channel, StringComparer.Ordinal))
            notifications.Add(Invalid(context, StandardHeaders.ChannelId,
                $"es obligatorio. Valores permitidos: {string.Join(", ", options.AllowedChannels)}."));

        var user = headers[StandardHeaders.UserId].ToString().Trim();
        if (requiresUserId && user.Length is 0 or > StandardHeaders.UserIdMaxLength)
            notifications.Add(Invalid(context, StandardHeaders.UserId,
                $"es obligatorio en comandos (máximo {StandardHeaders.UserIdMaxLength} caracteres)."));

        if (notifications.Count > 0)
            return (StatusCodes.Status400BadRequest, new NotificationEnvelope(notifications.Take(NotificationEnvelope.MaxItems).ToList()));

        if (context.User.Identity?.IsAuthenticated != true) return null;

        if (!string.Equals(context.User.FindFirst(SIRSecurity.ChannelClaim)?.Value, channel, StringComparison.Ordinal))
            return Forbidden(context, "El canal no coincide con el canal firmado en el token.");

        if (requiresUserId)
        {
            var clientId = context.User.FindFirst(SIRSecurity.ClientIdClaim)?.Value;
            var subject = context.User.FindFirst("sub")?.Value;
            if (string.IsNullOrWhiteSpace(clientId)
                || !string.Equals(clientId, subject, StringComparison.Ordinal))
                return Forbidden(context, "El token no identifica un cliente SIR válido.");
            if (!security.AuditUsers.TryGetValue(clientId, out var auditUser)
                || string.IsNullOrWhiteSpace(auditUser))
                return Forbidden(context, "El cliente no tiene un usuario técnico de auditoría configurado.");
            if (!string.Equals(auditUser, user, StringComparison.Ordinal))
                return Forbidden(context, "X-User-ID debe coincidir con el usuario técnico autorizado para el cliente.");
        }
        return null;
    }

    /// <summary>
    /// Crea la notificación de un header inválido.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="header">Nombre del header.</param>
    /// <param name="detail">Detalle de la regla incumplida.</param>
    /// <returns>Notificación 400.</returns>
    private static Notification Invalid(HttpContext context, string header, string detail) =>
        NotificationFactory.Create(context, StatusCodes.Status400BadRequest, ErrorCodes.InvalidHeader, $"El header {header} {detail}");

    /// <summary>
    /// Crea la respuesta 403 de un canal o usuario no autorizado.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Estado 403 y su sobre de notificaciones.</returns>
    private static (int StatusCode, NotificationEnvelope Envelope) Forbidden(HttpContext context, string message) =>
        (StatusCodes.Status403Forbidden,
            NotificationFactory.Envelope(context, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, message));
}
