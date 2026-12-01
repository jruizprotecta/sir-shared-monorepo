using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SIR.ServiceDefaults.Errors;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Security;

public static class SIRSecurity
{
    public const string ScopeClaim = "scope";

    public const string ChannelClaim = "channel";

    public const string ClientIdClaim = "client_id";

    public const string TokenExpiredHeader = "IS-TOKEN-EXPIRED";

    /// <summary>
    /// Registra la validación de emisor, audiencia, firma y vigencia, y las políticas por permiso.
    /// </summary>
    /// <param name="services">Servicios del proceso.</param>
    /// <param name="configuration">Configuración con la sección Security.</param>
    /// <param name="environment">Ambiente de ejecución.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddSIRSecurity(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection(SecurityOptions.SectionName);
        var options = section.Get<SecurityOptions>() ?? new SecurityOptions();
        services.Configure<SecurityOptions>(section);

        if (!options.Enabled && !environment.IsDevelopment() && !options.AllowDisabledOutsideDevelopment)
            throw new InvalidOperationException(
                "Security:Enabled=false solo se permite en Development. Configure Security:Authority y active la seguridad.");

        if (options.Enabled)
        {
            var authority = options.Authority?.TrimEnd('/');
            if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")
                || string.IsNullOrWhiteSpace(options.Audience))
                throw new InvalidOperationException("Security:Enabled=true requiere Security:Authority y Security:Audience.");
            if (options.ClockSkewSeconds is < 0 or > 120)
                throw new InvalidOperationException("Security:ClockSkewSeconds debe estar entre 0 y 120.");

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(jwt => ConfigureJwtBearer(jwt, authority!, options));
        }
        else
        {
            services.AddAuthentication();
        }

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, ScopePolicyProvider>();
        return services;
    }

    /// <summary>
    /// Indica si los claims scope o scp contienen el permiso solicitado.
    /// </summary>
    /// <param name="user">Identidad autenticada.</param>
    /// <param name="scope">Permiso requerido por el endpoint.</param>
    /// <returns>Verdadero si el permiso está asignado al cliente.</returns>
    public static bool HasScope(ClaimsPrincipal user, string scope) =>
        user.FindAll(ScopeClaim).Concat(user.FindAll("scp"))
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope, StringComparer.Ordinal);

    /// <summary>
    /// Configura la validación del JWT y las respuestas 401 y 403 con notificaciones.
    /// </summary>
    /// <param name="jwt">Opciones del esquema Bearer.</param>
    /// <param name="authority">Emisor sin barra final.</param>
    /// <param name="options">Opciones de seguridad.</param>
    private static void ConfigureJwtBearer(JwtBearerOptions jwt, string authority, SecurityOptions options)
    {
        jwt.Authority = authority;
        jwt.Audience = options.Audience;
        jwt.RequireHttpsMetadata = authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        jwt.MapInboundClaims = false;
        jwt.SaveToken = false;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authority,
            ValidateAudience = true,
            ValidAudience = options.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(options.ClockSkewSeconds),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = "sub",
        };
        jwt.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                if (context.Exception is SecurityTokenExpiredException)
                    context.Response.Headers[TokenExpiredHeader] = "true";
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("SIR.Security")
                    .LogWarning("JWT rechazado ({Reason}). Authority={Authority}", context.Exception.GetType().Name, authority);
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                var message = context.AuthenticateFailure switch
                {
                    SecurityTokenExpiredException => "El token de acceso expiró. Solicite uno nuevo.",
                    not null => "El token de acceso no es válido.",
                    _ => "Falta el token de acceso (header Authorization: Bearer).",
                };
                context.Response.Headers.WWWAuthenticate = "Bearer";
                return NotificationFactory.WriteAsync(
                    context.HttpContext, StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, message);
            },
            OnForbidden = context => NotificationFactory.WriteAsync(
                context.HttpContext, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden,
                "El token no tiene el permiso requerido para esta operación."),
        };
    }
}

internal sealed class ScopePolicyProvider(IOptions<AuthorizationOptions> options, IOptions<SecurityOptions> security)
    : DefaultAuthorizationPolicyProvider(options)
{
    private static readonly AuthorizationPolicy AllowAll =
        new AuthorizationPolicyBuilder().RequireAssertion(_ => true).Build();

    /// <summary>
    /// Obtiene una política registrada o crea una que exige autenticación y el permiso solicitado.
    /// </summary>
    /// <param name="policyName">Nombre de la política o permiso requerido.</param>
    /// <returns>Política encontrada o creada; los nombres reservados de YARP se devuelven sin cambios.</returns>
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var existing = await base.GetPolicyAsync(policyName);

        // YARP consulta estos nombres reservados antes de resolver AllowAnonymous o la política por defecto.
        if (policyName.Equals("anonymous", StringComparison.OrdinalIgnoreCase)
            || policyName.Equals("default", StringComparison.OrdinalIgnoreCase)) return existing;
        if (existing is not null) return existing;
        if (!security.Value.Enabled) return AllowAll;

        return new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => SIRSecurity.HasScope(context.User, policyName))
            .Build();
    }
}
