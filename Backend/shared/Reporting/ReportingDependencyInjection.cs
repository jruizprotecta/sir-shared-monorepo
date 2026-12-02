using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Assets;
using SIR.Reporting.Engines.Gotenberg;
using SIR.Reporting.Engines.MigraDoc;
using SIR.Reporting.Guardrails;

namespace SIR.Reporting;

public static class ReportingDependencyInjection
{
    /// <summary>
    /// Registra el motor transversal SIR.Reporting (PDFsharp/MigraDoc v6 + Scriban/Gotenberg + Guardrails)
    /// para que cualquier microservicio de SIR genere PDFs y vistas previas HTML desde sus propios DTOs.
    /// </summary>
    /// <param name="services">Colección de servicios del microservicio.</param>
    /// <param name="configuration">Configuración de la aplicación (sección opcional Reporting).</param>
    /// <returns>La misma colección para continuar el encadenamiento.</returns>
    public static IServiceCollection AddSIRReporting(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        var options = new ReportingOptions();
        configuration?.GetSection(ReportingOptions.SectionName).Bind(options);

        services.TryAddSingleton(options);
        services.TryAddSingleton<CorporateAssetCache>();
        services.TryAddSingleton<ReportingMetrics>();
        services.TryAddSingleton<BoundedConcurrencyGuard>();
        services.TryAddSingleton<MigraDocEngineAdapter>();
        services.TryAddSingleton<ScribanHtmlCompiler>();

        services.AddHttpClient<GotenbergEngineAdapter>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Max(10, options.RenderTimeoutSeconds));
        });

        services.TryAddSingleton<IPdfReportGenerator, PdfReportGenerator>();
        return services;
    }
}
