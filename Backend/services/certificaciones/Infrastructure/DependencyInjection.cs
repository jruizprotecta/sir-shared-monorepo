using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Infrastructure.Adapters.InMemory;

namespace SIR.Certificaciones.Infrastructure;

public static class DependencyInjection
{

    /// <summary>
    /// Registra el repositorio en memoria de la API de prueba. Solo se admite en Development: esta API no se conecta
    /// a ninguna base de datos. Un servicio real registraría aquí su adaptador (por ejemplo, con SIR.Data.Oracle).
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="environment">Ambiente de ejecución.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddCertificacionesInfrastructure(this IServiceCollection services, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException(
                "La API de prueba de Certificaciones usa datos en memoria y solo se admite en Development.");
        services.AddSingleton<IStudyCertificateRepository, CertificacionesRepository>();
        return services;
    }
}
