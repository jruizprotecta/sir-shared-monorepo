using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIR.ServiceDefaults.Hosting;
using SIR.ServiceDefaults.Security;

namespace SIR.Api.Common;

public static class SIRApi
{

    /// <summary>
    /// Registra la base común y las reglas propias de las APIs de negocio.
    /// </summary>
    /// <param name="builder">Constructor de la aplicación web.</param>
    /// <param name="title">Título del documento OpenAPI; por defecto, el nombre de la aplicación.</param>
    /// <param name="addOpenApi">Falso cuando el proceso publica su propio catálogo, como el Gateway.</param>
    /// <returns>El mismo constructor para continuar la configuración.</returns>
    public static WebApplicationBuilder AddSIRApi(this WebApplicationBuilder builder, string? title = null, bool addOpenApi = true)
    {
        // Las APIs de negocio y el Gateway siempre validan tokens reales del emisor SIR, incluso en Development.
        if (!builder.Configuration.GetValue<bool>($"{SecurityOptions.SectionName}:{nameof(SecurityOptions.Enabled)}"))
            throw new InvalidOperationException("Las APIs de negocio y el Gateway requieren Security:Enabled=true.");

        builder.AddSIRServiceDefaults(title ?? builder.Environment.ApplicationName, addOpenApi);
        builder.Services.Configure<MvcOptions>(options =>
        {
            options.Filters.Add<StrictContractResourceFilter>();
            options.ModelBinderProviders.Insert(0, new IsoDateOnlyModelBinderProvider());
        });
        return builder;
    }

    /// <summary>
    /// Aplica el pipeline común de los procesos HTTP de SIR.
    /// </summary>
    /// <param name="app">Aplicación web.</param>
    /// <param name="mapApiReference">Falso cuando el proceso publica su propio Scalar, como el Gateway.</param>
    /// <returns>La misma aplicación para continuar la configuración.</returns>
    public static WebApplication UseSIRApi(this WebApplication app, bool mapApiReference = true) =>
        app.UseSIRServiceDefaults(mapApiReference);
}
