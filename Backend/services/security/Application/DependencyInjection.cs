using Microsoft.Extensions.DependencyInjection;
using SIR.Application.Common.Messaging;

namespace SIR.Security.Application;

public static class DependencyInjection
{

    /// <summary>
    /// Registra por convención los handlers de comandos y consultas del ensamblado.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddSecurityApplication(this IServiceCollection services) =>
        services.AddSIRHandlers(typeof(DependencyInjection).Assembly);
}
