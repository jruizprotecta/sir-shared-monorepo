using Microsoft.Extensions.DependencyInjection;
using SIR.Application.Common.Messaging;

namespace SIR.Certificaciones.Application;

public static class DependencyInjection
{

    /// <summary>
    /// Registra por convención los handlers de consultas y comandos del ensamblado.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddCertificacionesApplication(this IServiceCollection services) =>
        services.AddSIRHandlers(typeof(DependencyInjection).Assembly);
}
