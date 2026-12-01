using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SIR.ServiceDefaults.Errors;
using SIR.SharedKernel.Results;

namespace SIR.Api.Common;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class StrictContractAttribute : Attribute
{
    public bool AllowPagination { get; init; } = true;
}

internal sealed class StrictContractResourceFilter : IAsyncResourceFilter
{
    private const int MaxBodyBytes = 65_536;

    /// <summary>
    /// Valida el cuerpo y la consulta de la petición y responde 400 o 415 si incumplen el contrato.
    /// </summary>
    /// <param name="context">Contexto del recurso.</param>
    /// <param name="next">Continuación del pipeline MVC.</param>
    /// <returns>Tarea de la validación y del resto del pipeline.</returns>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<StrictContractAttribute>().LastOrDefault() is not { } contract)
        {
            await next();
            return;
        }

        var failure = await ValidateBodyAsync(context) ?? ValidateQuery(context, contract);
        if (failure is { } error)
        {
            context.Result = new ObjectResult(NotificationFactory.Envelope(context.HttpContext, error.Status, error.Code, error.Message))
            {
                StatusCode = error.Status,
            };
            return;
        }
        await next();
    }

    /// <summary>
    /// Comprueba tipo de contenido, tamaño y presencia del cuerpo según lo que espera la acción.
    /// </summary>
    /// <param name="context">Contexto del recurso.</param>
    /// <returns>Error del contrato o nulo si el cuerpo es válido.</returns>
    private static async Task<(int Status, string Code, string Message)?> ValidateBodyAsync(ResourceExecutingContext context)
    {
        var httpContext = context.HttpContext;
        var request = httpContext.Request;
        var expectsBody = context.ActionDescriptor.Parameters.Any(p => p.BindingInfo?.BindingSource == BindingSource.Body);
        var hasBody = request.ContentLength > 0 || request.Headers.ContainsKey("Transfer-Encoding");

        if (!hasBody)
            return expectsBody ? (400, ErrorCodes.BadRequest, "El cuerpo debe ser un objeto JSON.") : null;
        if (!request.HasJsonContentType())
            return (StatusCodes.Status415UnsupportedMediaType, ErrorCodes.BadRequest, "Se requiere application/json.");
        if (request.ContentLength > MaxBodyBytes)
            return (400, ErrorCodes.BadRequest, "El cuerpo excede el tamaño permitido.");

        request.EnableBuffering();
        var buffer = new byte[8192];
        var total = 0;
        int read;
        while ((read = await request.Body.ReadAsync(buffer, httpContext.RequestAborted)) > 0)
        {
            total += read;
            if (total > MaxBodyBytes) return (400, ErrorCodes.BadRequest, "El cuerpo excede el tamaño permitido.");
        }
        request.Body.Position = 0;

        if (expectsBody)
            return total == 0 ? (400, ErrorCodes.BadRequest, "El cuerpo debe ser un objeto JSON.") : null;
        if (total == 0) return null;

        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: httpContext.RequestAborted);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return (400, ErrorCodes.BadRequest, "El cuerpo debe ser un objeto JSON.");
            if (document.RootElement.EnumerateObject().Any())
                return (400, ErrorCodes.BadRequest, "El cuerpo contiene un atributo no permitido.");
            return null;
        }
        catch (JsonException)
        {
            return (400, ErrorCodes.BadRequest, "El cuerpo JSON no cumple el contrato.");
        }
        finally
        {
            request.Body.Position = 0;
        }
    }

    /// <summary>
    /// Rechaza parámetros de consulta no declarados o repetidos.
    /// </summary>
    /// <param name="context">Contexto del recurso.</param>
    /// <param name="contract">Configuración del contrato estricto.</param>
    /// <returns>Error del contrato o nulo si la consulta es válida.</returns>
    private static (int Status, string Code, string Message)? ValidateQuery(
        ResourceExecutingContext context, StrictContractAttribute contract)
    {
        var allowed = context.ActionDescriptor.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Query)
            .Select(p => p.BindingInfo?.BinderModelName ?? p.Name)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var query in context.HttpContext.Request.Query)
        {
            var isPagination = contract.AllowPagination && query.Key is "page_number" or "limit_records";
            if (!allowed.Contains(query.Key) && !isPagination)
                return (400, ErrorCodes.BadRequest, $"Parámetro de consulta no permitido: {query.Key}.");
            if (query.Value.Count != 1)
                return (400, ErrorCodes.BadRequest, $"No se admiten parámetros repetidos: {query.Key}.");
        }
        return null;
    }
}
