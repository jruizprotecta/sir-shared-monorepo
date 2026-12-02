using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Infrastructure.Adapters.InMemory;
using SIR.Certificaciones.Infrastructure.Adapters.Reporting;
using SIR.Reporting;

namespace SIR.Certificaciones.Infrastructure;

public static class DependencyInjection
{

    /// <summary>
    /// Registra el repositorio en memoria y el adaptador de reportería de la API de prueba. Solo se admite en
    /// Development: esta API no se conecta a ninguna base de datos. Un servicio real registraría aquí su adaptador
    /// de datos (por ejemplo, con SIR.Data.Oracle) junto con AddSIRReporting.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="environment">Ambiente de ejecución.</param>
    /// <param name="configuration">Configuración opcional del proceso (sección Reporting).</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddCertificacionesInfrastructure(
        this IServiceCollection services,
        IHostEnvironment environment,
        IConfiguration? configuration = null)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException(
                "La API de prueba de Certificaciones usa datos en memoria y solo se admite en Development.");
        services.AddSingleton<IStudyCertificateRepository, CertificacionesRepository>();
        services.AddSIRReporting(configuration);
        services.AddSingleton<IStudyCertificatesReportRenderer, CertificacionesReportRenderer>();
        return services;
    }
}
