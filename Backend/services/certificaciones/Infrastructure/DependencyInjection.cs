using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Infrastructure.Adapters.Oracle;
using SIR.Data.Oracle;

namespace SIR.Certificaciones.Infrastructure;

public static class DependencyInjection
{

    /// <summary>
    /// Registra el adaptador Oracle de Certificaciones con el catálogo de packages requerido.
    /// Solo se admite <c>Execution:Mode = Oracle</c>.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="configuration">Configuración de ejecución, esquemas y packages Oracle.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddCertificacionesInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration) =>
        services.AddOracleInfrastructure<IStudyCertificateRepository, CertificacionesRepository>(
            configuration,
            OraclePackage.StudyCertificates);
}
