using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SIR.Application.Common.Messaging;

public static class HandlerRegistration
{
    private static readonly Type[] HandlerInterfaces =
        [typeof(IQueryHandler<,>), typeof(ICommandHandler<>), typeof(ICommandHandler<,>)];

    /// <summary>
    /// Registra con duración por solicitud el despachador común y todos los handlers de consultas y comandos del
    /// ensamblado, incluidos los internos.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="assembly">Ensamblado de la capa Application que contiene los handlers.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddSIRHandlers(this IServiceCollection services, Assembly assembly)
    {
        services.TryAddScoped<IRequestDispatcher, RequestDispatcher>();
        var implementations = assembly.GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false });
        foreach (var implementation in implementations)
        {
            foreach (var service in implementation.GetInterfaces()
                         .Where(i => i.IsGenericType && HandlerInterfaces.Contains(i.GetGenericTypeDefinition())))
            {
                services.TryAddScoped(service, implementation);
            }
        }
        return services;
    }
}
