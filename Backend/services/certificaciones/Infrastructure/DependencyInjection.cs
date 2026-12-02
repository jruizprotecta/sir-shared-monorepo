using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Infrastructure.Adapters.Oracle;
using SIR.Data.Oracle;

namespace SIR.Certificaciones.Infrastructure;

public static class DependencyInjection
{

    /// <summary>
    /// Registra el adaptador de Certificaciones según el modo configurado (Execution:Mode = Oracle o Demo).
    /// El modo Demo solo se admite en Development y utiliza DemoOracleExecutor en memoria.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="configuration">Configuración de ejecución, esquemas y packages Oracle.</param>
    /// <param name="environment">Ambiente de ejecución para impedir Demo fuera de Development.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddCertificacionesInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment) =>
        services.AddOracleInfrastructure<IStudyCertificateRepository, CertificacionesRepository, DemoOracleExecutor>(
            configuration,
            environment,
            OraclePackage.StudyCertificates);
}
