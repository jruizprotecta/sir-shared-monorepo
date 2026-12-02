using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SIR.Data.Oracle;

public static class OracleDependencyInjection
{

    /// <summary>
    /// Registra el repositorio, el catálogo de packages y el ejecutor Oracle con la comprobación de salud "ready".
    /// Solo admite <c>Execution:Mode = Oracle</c>.
    /// </summary>
    /// <typeparam name="TRepositoryInterface">Puerto de persistencia del servicio.</typeparam>
    /// <typeparam name="TRepository">Adaptador que implementa el puerto.</typeparam>
    /// <param name="services">Servicios del proceso.</param>
    /// <param name="configuration">Configuración del servicio.</param>
    /// <param name="requiredPackages">Claves de los packages que utiliza el adaptador.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddOracleInfrastructure<TRepositoryInterface, TRepository>(
        this IServiceCollection services, IConfiguration configuration, params OraclePackageKey[] requiredPackages)
        where TRepositoryInterface : class
        where TRepository : class, TRepositoryInterface
    {
        var options = new RepositoryOptions(configuration);
        services.AddSingleton(options);
        services.AddSingleton(OraclePackageCatalog.Load(configuration, requiredPackages));

        if (configuration["Execution:Mode"] != "Oracle")
            throw new InvalidOperationException("Execution:Mode debe ser Oracle.");
        _ = options.SuccessCode;
        var connection = configuration.GetConnectionString("Oracle")
            ?? throw new InvalidOperationException("Configurar ConnectionStrings:Oracle fuera del código.");
        var limit = configuration.GetValue("Oracle:MaxCursorRows", 10000);
        if (limit < 1) throw new InvalidOperationException("Oracle:MaxCursorRows debe ser positivo.");

        var executor = new OracleExecutor(new(connection, limit));
        services.AddSingleton<IOracleExecutor>(executor);
        services.AddHealthChecks().AddAsyncCheck("oracle",
            async cancellationToken => await executor.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Oracle no disponible."),
            tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
        services.AddScoped<TRepositoryInterface, TRepository>();
        return services;
    }
}
