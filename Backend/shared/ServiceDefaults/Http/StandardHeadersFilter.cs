using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SIR.ServiceDefaults.Errors;
using SIR.ServiceDefaults.Hosting;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Http;

internal sealed class StandardHeadersFilter(
    IOptions<SIROptions> options,
    IOptions<SecurityOptions> security,
    ILogger<StandardHeadersFilter> logger) : IActionFilter
{

    /// <summary>
    /// Valida los headers antes de ejecutar la acción y registra auditoría en comandos autenticados.
    /// </summary>
    /// <param name="context">Contexto de la acción.</param>
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<SkipStandardHeadersAttribute>().Any()) return;

        var anonymous = metadata.OfType<IAllowAnonymous>().Any();
        if (security.Value.Enabled && !anonymous && !metadata.OfType<IAuthorizeData>().Any(a => !string.IsNullOrWhiteSpace(a.Policy)))
        {
            context.Result = new ObjectResult(NotificationFactory.Envelope(context.HttpContext, 403, ErrorCodes.Forbidden,
                "La operación no tiene un permiso definido.")) { StatusCode = 403 };
            return;
        }

        var requiresUserId = metadata.OfType<RequiresUserIdAttribute>().Any()
            || metadata.OfType<OperationSecurityAttribute>().Any(a => a.IsCommand);
        if (StandardHeadersValidator.Validate(context.HttpContext, options.Value, security.Value, requiresUserId) is { } failure)
        {
            context.Result = new ObjectResult(failure.Envelope) { StatusCode = failure.StatusCode };
            return;
        }

        if (requiresUserId && context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            var clientId = context.HttpContext.User.FindFirst(SIRSecurity.ClientIdClaim)?.Value ?? "";
            var auditUser = context.HttpContext.Request.Headers[StandardHeaders.UserId].ToString().Trim();
            logger.LogInformation("Command {Method} {Path}; client_id={ClientId}; audit_user={AuditUser}",
                context.HttpContext.Request.Method, context.HttpContext.Request.Path, clientId, auditUser);
        }
    }

    /// <summary>
    /// No realiza acciones después de ejecutar la acción.
    /// </summary>
    /// <param name="context">Contexto de la acción ejecutada.</param>
    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
