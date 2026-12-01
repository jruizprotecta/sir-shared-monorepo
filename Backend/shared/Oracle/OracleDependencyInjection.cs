using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace SIR.Data.Oracle;

public static class OracleDependencyInjection
{

    /// <summary>
    /// Registra el repositorio, el catálogo de packages y el ejecutor del modo activo (Execution:Mode = Oracle o Demo).
    /// El modo Demo solo se admite en Development. En modo Oracle agrega la comprobación de salud con etiqueta "ready".
    /// </summary>
    /// <typeparam name="TRepositoryInterface">Puerto de persistencia del servicio.</typeparam>
    /// <typeparam name="TRepository">Adaptador que implementa el puerto.</typeparam>
    /// <typeparam name="TDemoExecutor">Ejecutor simulado del modo Demo.</typeparam>
    /// <param name="services">Servicios del proceso.</param>
    /// <param name="configuration">Configuración del servicio.</param>
    /// <param name="environment">Ambiente de ejecución para impedir el modo Demo fuera de Development.</param>
    /// <param name="requiredPackages">Claves de los packages que utiliza el adaptador.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddOracleInfrastructure<TRepositoryInterface, TRepository, TDemoExecutor>(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment,
        params OraclePackageKey[] requiredPackages)
        where TRepositoryInterface : class
        where TRepository : class, TRepositoryInterface
        where TDemoExecutor : class, IOracleExecutor
    {
        AddOracleCore(services, configuration, requiredPackages, demo =>
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Execution:Mode=Demo solo se admite en Development.");
            demo.AddSingleton<IOracleExecutor, TDemoExecutor>();
        });
        services.AddScoped<TRepositoryInterface, TRepository>();
        return services;
    }

    /// <summary>
    /// Registra el repositorio, el catálogo y el ejecutor Oracle sin modo Demo.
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
        AddOracleCore(services, configuration, requiredPackages,
            _ => throw new InvalidOperationException("Este servicio no tiene modo Demo; use Execution:Mode=Oracle."));
        services.AddScoped<TRepositoryInterface, TRepository>();
        return services;
    }

    /// <summary>
    /// Registra opciones, catálogo y el ejecutor según el modo configurado.
    /// </summary>
    /// <param name="services">Servicios del proceso.</param>
    /// <param name="configuration">Configuración del servicio.</param>
    /// <param name="requiredPackages">Claves de los packages requeridos.</param>
    /// <param name="addDemoExecutor">Registro del ejecutor simulado.</param>
    private static void AddOracleCore(IServiceCollection services, IConfiguration configuration,
        OraclePackageKey[] requiredPackages, Action<IServiceCollection> addDemoExecutor)
    {
        var options = new RepositoryOptions(configuration);
        services.AddSingleton(options);
        services.AddSingleton(OraclePackageCatalog.Load(configuration, requiredPackages));
        if (options.Demo)
        {
            addDemoExecutor(services);
            return;
        }

        if (configuration["Execution:Mode"] != "Oracle")
            throw new InvalidOperationException("Execution:Mode debe ser Demo u Oracle.");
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
    }
}
