using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Errors;
using SIR.ServiceDefaults.Http;
using SIR.ServiceDefaults.OpenApi;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Context;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Hosting;

public static class SIRServiceDefaults
{
    public const string CorsPolicy = "sir-front";

    /// <summary>
    /// Registra logging, JSON, controladores, errores, headers estándar, CORS, salud, seguridad y OpenAPI.
    /// </summary>
    /// <param name="builder">Constructor de la aplicación web.</param>
    /// <param name="title">Título del documento OpenAPI.</param>
    /// <param name="addOpenApi">Falso cuando el proceso publica su propio catálogo, como el Gateway.</param>
    /// <returns>El mismo constructor para continuar la configuración.</returns>
    public static WebApplicationBuilder AddSIRServiceDefaults(this WebApplicationBuilder builder, string title, bool addOpenApi = true)
    {
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Logging.AddSimpleConsole(console =>
        {
            console.IncludeScopes = true;
            console.SingleLine = true;
            console.TimestampFormat = "HH:mm:ss ";
        });

        var services = builder.Services;
        var section = builder.Configuration.GetSection(SIROptions.SectionName);
        services.AddOptions<SIROptions>().Bind(section).ValidateOnStart();
        services.AddHttpContextAccessor();
        services.AddScoped<IRequestContext, HttpRequestContext>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddHealthChecks();

        services.ConfigureHttpJsonOptions(options => SIRJson.Configure(options.SerializerOptions));
        services
            .AddControllers(options =>
            {
                options.Filters.Add<StandardHeadersFilter>();

                // Los errores de validación usan el nombre JSON (snake_case), no el de C#.
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider(JsonNamingPolicy.SnakeCaseLower));
            })
            .AddJsonOptions(options => SIRJson.Configure(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = InvalidModelState);

        var sir = section.Get<SIROptions>() ?? new SIROptions();
        var origins = sir.CorsOrigins.Length > 0 ? sir.CorsOrigins
            : builder.Environment.IsDevelopment() ? ["http://localhost:4200"] : Array.Empty<string>();
        if (origins.Any(origin => origin.Contains('*')))
            throw new InvalidOperationException("SIR:CorsOrigins no admite comodines (*).");
        services.AddCors(cors => cors.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(StandardHeaders.CorrelationId, "Location", SIRSecurity.TokenExpiredHeader)));

        services.AddSIRSecurity(builder.Configuration, builder.Environment);
        if (addOpenApi) services.AddSIROpenApi(title, sir.TokenUrl);
        return builder;
    }

    /// <summary>
    /// Aplica errores, HTTPS, correlación, CORS, autenticación, autorización, controladores, salud y documentación.
    /// </summary>
    /// <param name="app">Aplicación web.</param>
    /// <param name="mapApiReference">Falso cuando el proceso publica su propio Scalar, como el Gateway.</param>
    /// <returns>La misma aplicación para continuar la configuración.</returns>
    public static WebApplication UseSIRServiceDefaults(this WebApplication app, bool mapApiReference = true)
    {
        app.UseExceptionHandler();
        var sir = app.Services.GetRequiredService<IOptions<SIROptions>>().Value;
        if (!app.Environment.IsDevelopment() && sir.RequireHttps)
        {
            // TLS 1.2+ lo termina IIS o el balanceador; aquí se fuerza HTTPS y HSTS.
            app.UseHsts();
            app.UseHttpsRedirection();
        }
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.Use(WriteSecurityHeadersAsync);
        app.UseRouting();
        app.UseCors(CorsPolicy);
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        MapHealth(app);

        // La documentación interactiva queda apagada en Production sin excepción.
        if (mapApiReference && !app.Environment.IsProduction() && (sir.EnableApiReference ?? app.Environment.IsDevelopment()))
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapScalarApiReference(options => options.WithTitle(app.Environment.ApplicationName)).AllowAnonymous();
            app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription().AllowAnonymous();
        }
        return app;
    }

    /// <summary>
    /// Agrega cabeceras HTTP defensivas a las respuestas; en rutas /v1 impide el cacheo y el embebido en marcos.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="next">Siguiente middleware del pipeline.</param>
    /// <returns>Tarea del pipeline.</returns>
    private static Task WriteSecurityHeadersAsync(HttpContext context, RequestDelegate next)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            if (context.Request.Path.StartsWithSegments("/v1"))
            {
                headers.XFrameOptions = "DENY";
                if (string.IsNullOrEmpty(headers.CacheControl))
                    headers.CacheControl = "no-store";
            }
            return Task.CompletedTask;
        });
        return next(context);
    }

    /// <summary>
    /// Publica /health y /health/live (proceso disponible) y /health/ready (dependencias con etiqueta "ready").
    /// </summary>
    /// <param name="app">Aplicación web.</param>
    private static void MapHealth(WebApplication app)
    {
        var live = new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteHealth };
        app.MapHealthChecks("/health", live).AllowAnonymous();
        app.MapHealthChecks("/health/live", live).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteHealth,
        }).AllowAnonymous();
    }

    /// <summary>
    /// Construye la respuesta 400 de validación con una notificación por campo, o una única si el JSON es inválido.
    /// </summary>
    /// <param name="context">Contexto de la acción.</param>
    /// <returns>Respuesta 400 con notificaciones.</returns>
    private static IActionResult InvalidModelState(ActionContext context)
    {
        var errors = context.ModelState.Where(entry => entry.Value is { Errors.Count: > 0 }).ToList();
        var jsonError = errors.SelectMany(entry => entry.Value!.Errors).Any(error =>
            error.Exception is JsonException or InputFormatterException || error.Exception?.InnerException is JsonException);
        if (jsonError)
            return new BadRequestObjectResult(NotificationFactory.Envelope(context.HttpContext,
                StatusCodes.Status400BadRequest, ErrorCodes.BadRequest, "El cuerpo JSON no cumple el contrato."));

        var notifications = errors
            .SelectMany(entry => entry.Value!.Errors.Select(error =>
                NotificationFactory.Create(context.HttpContext, StatusCodes.Status400BadRequest, ErrorCodes.InvalidField,
                    Describe(entry.Key, error.ErrorMessage))))
            .Take(NotificationEnvelope.MaxItems)
            .ToList();
        return new BadRequestObjectResult(new NotificationEnvelope(notifications));
    }

    /// <summary>
    /// Antepone el nombre del campo al mensaje de validación.
    /// </summary>
    /// <param name="key">Ruta del campo en el estado del modelo.</param>
    /// <param name="message">Mensaje de validación.</param>
    /// <returns>Mensaje público.</returns>
    private static string Describe(string key, string message)
    {
        var field = key.TrimStart('$', '.');
        if (string.IsNullOrWhiteSpace(message)) message = "valor no válido.";
        return string.IsNullOrEmpty(field) ? message : $"{field}: {message}";
    }

    /// <summary>
    /// Escribe el estado de salud en JSON snake_case.
    /// </summary>
    /// <param name="context">Contexto de la petición.</param>
    /// <param name="report">Resultado de las comprobaciones.</param>
    /// <returns>Tarea de escritura.</returns>
    private static Task WriteHealth(HttpContext context, HealthReport report)
    {
        var body = new
        {
            Status = report.Status.ToString(),
            Checks = report.Entries.Select(entry => new
            {
                Name = entry.Key,
                Status = entry.Value.Status.ToString(),
                entry.Value.Description,
            }),
        };
        return context.Response.WriteAsJsonAsync(body, SIRJson.Options);
    }
}
