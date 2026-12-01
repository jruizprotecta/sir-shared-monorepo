using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SIR.Security.Application.Ports;
using SIR.Security.Infrastructure.Crypto;
using SIR.Security.Infrastructure.InMemory;
using SIR.Security.Infrastructure.Signing;
using SIR.Security.Infrastructure.SqlServer;

namespace SIR.Security.Infrastructure;

public static class DependencyInjection
{
    public const string SectionName = "SecurityApi";

    /// <summary>
    /// SecurityApi:Store = SqlServer (base de seguridad) | InMemory (cliente local de User Secrets).
    /// SecurityApi:Signing:Source = Certificate (almacén de Windows) | Ephemeral (clave en memoria).
    /// InMemory y Ephemeral están prohibidos en Production.
    /// </summary>
    /// <param name="services">Colección de servicios del proceso.</param>
    /// <param name="configuration">Configuración combinada, incluidos los secretos locales.</param>
    /// <param name="environment">Ambiente de ejecución.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddSecurityInfrastructure(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection(SectionName);
        var issuer = section["Issuer"]?.TrimEnd('/');
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException("Configure SecurityApi:Issuer (URL del servicio = Security:Authority de las APIs).");
        var audience = string.IsNullOrWhiteSpace(section["Audience"]) ? "sir-api" : section["Audience"]!;

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new TokenSettings { Issuer = issuer!, Audience = audience });

        if (string.Equals(section["Store"], "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            Guard(environment, "SecurityApi:Store=InMemory");
            services.AddSingleton<IApiClientStore>(new InMemoryApiClientStore(ReadDevelopmentClient(section), TimeProvider.System));
        }
        else
        {
            services.AddSingleton(new SqlServerSettings(configuration.GetConnectionString("SecurityDb")));
            services.AddScoped<IApiClientStore, SqlServerApiClientStore>();
            services.AddHealthChecks().AddCheck<SecurityDatabaseHealthCheck>("security-db", tags: ["ready"],
                timeout: TimeSpan.FromSeconds(3));
        }

        var signing = section.GetSection("Signing").Get<SigningOptions>() ?? new SigningOptions();
        if (string.Equals(signing.Source, "Ephemeral", StringComparison.OrdinalIgnoreCase))
        {
            Guard(environment, "SecurityApi:Signing:Source=Ephemeral");
            services.AddSingleton<ISigningKeyStore, EphemeralSigningKeyStore>();
        }
        else
        {
            // Se carga al arrancar: si el certificado no existe o no tiene clave privada, el servicio no inicia.
            services.AddSingleton<ISigningKeyStore>(new CertificateSigningKeyStore(signing));
        }

        services.AddSingleton<ISecretHasher, Pbkdf2SecretHasher>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services.AddSingleton<IPublicKeySet, PublicKeySet>();
        return services;
    }

    /// <summary>
    /// Lee y valida el cliente local; su secreto debe venir de User Secrets o de una variable de entorno.
    /// </summary>
    /// <param name="section">Sección SecurityApi.</param>
    /// <returns>Cliente local validado.</returns>
    private static DevelopmentClientOptions ReadDevelopmentClient(IConfigurationSection section)
    {
        var client = section.GetSection("DevelopmentClient").Get<DevelopmentClientOptions>() ?? new DevelopmentClientOptions();
        if (string.IsNullOrWhiteSpace(client.ClientSecret) || client.ClientSecret.Length < 32
            || client.ClientSecret.Contains("REEMPLAZAR", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Configure SecurityApi:DevelopmentClient:ClientSecret en User Secrets con al menos 32 caracteres.");
        if (string.IsNullOrWhiteSpace(client.ClientId) || client.ClientId.Length > 50 || client.ClientSecret.Length > 200
            || client.ChannelId is not ("CORE" or "BRK" or "MDX") || client.AccessTokenTtlMinutes is < 5 or > 60
            || client.Scopes.Length == 0 || client.Scopes.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Revise la configuración de SecurityApi:DevelopmentClient.");
        return client;
    }

    /// <summary>
    /// Impide adaptadores de desarrollo en Production.
    /// </summary>
    /// <param name="environment">Ambiente de ejecución.</param>
    /// <param name="setting">Configuración rechazada.</param>
    private static void Guard(IHostEnvironment environment, string setting)
    {
        if (environment.IsProduction()) throw new InvalidOperationException($"{setting} no está permitido en Production.");
    }
}
