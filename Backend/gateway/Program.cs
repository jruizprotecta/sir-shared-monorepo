using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using SIR.Api.Common;
using SIR.ServiceDefaults.Errors;
using SIR.ServiceDefaults.Hosting;
using SIR.ServiceDefaults.Http;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Results;
using Yarp.ReverseProxy.Transforms;

namespace SIR.Gateway;

public static class Program
{

    /// <summary>
    /// Inicia el Gateway con autorización por ruta, headers estándar y sin lógica de negocio.
    /// </summary>
    /// <param name="args">Argumentos de inicio del proceso.</param>
    /// <returns>Tarea que termina al detener el Gateway.</returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddSIRApi("SIR · Gateway", addOpenApi: false);
        builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
            .AddTransforms(transforms => transforms.AddResponseTransform(context =>
            {
                // El destino y el Gateway definen este header: se conserva una sola correlación, la del destino.
                if (context.ProxyResponse?.Headers.TryGetValues(StandardHeaders.CorrelationId, out var values) == true)
                    context.HttpContext.Response.Headers[StandardHeaders.CorrelationId] = values.FirstOrDefault();
                return ValueTask.CompletedTask;
            }));

        var app = builder.Build();
        app.UseSIRApi(mapApiReference: false);
        app.Use(ValidateProxiedHeadersAsync);
        app.Use(async (context, next) =>
        {
            await next(context);
            if (!context.Response.HasStarted && context.Response.StatusCode is 502 or 503)
                await NotificationFactory.WriteAsync(context, StatusCodes.Status503ServiceUnavailable, ErrorCodes.DependencyUnavailable,
                    "El servicio solicitado no está disponible.");
        });

        // Interfaz de pruebas sobre el contrato agregado; apagada en Production sin excepción.
        if (!app.Environment.IsProduction()
            && (app.Configuration.GetValue<bool?>("SIR:EnableApiReference") ?? app.Environment.IsDevelopment()))
        {
            app.MapScalarApiReference(options => options.WithTitle("SIR · API")
                .WithOpenApiRoutePattern("/openapi/{documentName}.json")).AllowAnonymous();
            app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription().AllowAnonymous();
        }
        app.MapReverseProxy();
        await app.RunAsync();
    }

    /// <summary>
    /// Aplica a las rutas /v1 enrutadas por YARP las mismas reglas de headers que las APIs: correlación, canal
    /// permitido y canal igual al del token. El usuario de auditoría lo valida cada API.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="next">Siguiente middleware.</param>
    /// <returns>Tarea del pipeline.</returns>
    private static async Task ValidateProxiedHeadersAsync(HttpContext context, RequestDelegate next)
    {
        if (context.GetEndpoint() is not null && context.Request.Path.StartsWithSegments("/v1"))
        {
            var services = context.RequestServices;
            var failure = StandardHeadersValidator.Validate(context, services.GetRequiredService<IOptions<SIROptions>>().Value,
                services.GetRequiredService<IOptions<SecurityOptions>>().Value, requiresUserId: false);
            if (failure is { } error)
            {
                await NotificationFactory.WriteAsync(context, error.StatusCode, error.Envelope);
                return;
            }
        }
        await next(context);
    }
}
