using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Http;
using SIR.ServiceDefaults.Security;

namespace SIR.ServiceDefaults.OpenApi;

internal static class SIROpenApi
{
    public const string SecuritySchemeName = "oauth2";

    public const string BearerSchemeName = "bearer";

    public const int MaxCollectionItems = 1000;

    // Permiso de cada operación: lo registra el transformer de operación y lo usa el de documento.
    private static readonly ConditionalWeakTable<OpenApiOperation, string> Scopes = new();

    /// <summary>
    /// Registra el documento OpenAPI y sus transformers.
    /// </summary>
    /// <param name="services">Servicios del proceso.</param>
    /// <param name="title">Título del documento.</param>
    /// <param name="tokenUrl">URL del endpoint de tokens.</param>
    /// <returns>La colección para continuar el registro.</returns>
    public static IServiceCollection AddSIROpenApi(this IServiceCollection services, string title, string tokenUrl)
    {
        services.AddOpenApi(options =>
        {
            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;

                var scope = metadata.OfType<AuthorizeAttribute>().Select(a => a.Policy).FirstOrDefault(p => p is not null);
                if (scope is not null) Scopes.AddOrUpdate(operation, scope);

                if (metadata.OfType<SkipStandardHeadersAttribute>().Any()) return Task.CompletedTask;

                operation.Parameters ??= new List<IOpenApiParameter>();
                AddHeader(operation, StandardHeaders.CorrelationId, false,
                    "UUID de trazabilidad. Si no se envía se genera; siempre se devuelve en la respuesta.", Guid.Empty.ToString());
                AddHeader(operation, StandardHeaders.ChannelId, true, "Canal de origen: BRK, MDX o CORE.", "CORE");
                if (metadata.OfType<RequiresUserIdAttribute>().Any()
                    || metadata.OfType<OperationSecurityAttribute>().Any(a => a.IsCommand))
                    AddHeader(operation, StandardHeaders.UserId, true,
                        "Usuario de auditoría (máximo 10 caracteres). Obligatorio en comandos.", "USUARIO");
                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, context, _) =>
            {
                var type = context.JsonTypeInfo.Type;

                // Rechazar atributos no declarados en todo cuerpo de petición (en ejecución ya responde 400).
                if (type.Name.EndsWith("Request", StringComparison.Ordinal))
                    schema.AdditionalPropertiesAllowed = false;

                // maxItems obligatorio en toda colección.
                if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Enumerable && type != typeof(string))
                {
                    schema.MaxItems ??= string.Equals(context.JsonPropertyInfo?.Name, "notifications", StringComparison.Ordinal)
                        ? NotificationEnvelope.MaxItems
                        : MaxCollectionItems;
                }

                // Tipado numérico estricto (int32, int64 o double).
                if (schema.Type is { } schemaType && schema.Format is null)
                {
                    if (schemaType.HasFlag(JsonSchemaType.Integer))
                        schema.Format = type == typeof(long) || type == typeof(long?) ? "int64" : "int32";
                    else if (schemaType.HasFlag(JsonSchemaType.Number)) schema.Format = "double";
                }
                return Task.CompletedTask;
            });

            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = title,
                    Version = "v1",
                    Description = "SIR. Headers X-Correlation-ID, X-Channel-ID y X-User-ID (comandos); errores en "
                        + "notifications[] con código E-<ámbito>-<nnnn>.",
                };

                var operations = (document.Paths?.Values ?? Enumerable.Empty<IOpenApiPathItem>())
                    .SelectMany(path => path.Operations?.Values ?? Enumerable.Empty<OpenApiOperation>())
                    .ToList();
                var allScopes = operations
                    .Select(operation => Scopes.TryGetValue(operation, out var value) ? value : null)
                    .OfType<string>()
                    .Distinct()
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .ToDictionary(value => value, value => value);

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[SecuritySchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.OAuth2,
                    Description = "OAuth 2.0 Client Credentials (M2M). JWT con vigencia de 5 a 60 minutos.",
                    Flows = new OpenApiOAuthFlows
                    {
                        ClientCredentials = new OpenApiOAuthFlow
                        {
                            TokenUrl = Uri.TryCreate(tokenUrl, UriKind.RelativeOrAbsolute, out var uri)
                                ? uri
                                : new Uri("/v1/security/tokens", UriKind.Relative),
                            Scopes = allScopes,
                        },
                    },
                };
                document.Components.SecuritySchemes[BearerSchemeName] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "access_token emitido por POST /v1/security/tokens (client_id + client_secret).",
                };

                foreach (var operation in operations)
                {
                    if (!Scopes.TryGetValue(operation, out var scope)) continue;
                    operation.Security ??= new List<OpenApiSecurityRequirement>();
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(SecuritySchemeName, document)] = [scope],
                    });
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(BearerSchemeName, document)] = [],
                    });
                }
                return Task.CompletedTask;
            });
        });
        return services;
    }

    /// <summary>
    /// Agrega un header documentado a la operación.
    /// </summary>
    /// <param name="operation">Operación OpenAPI.</param>
    /// <param name="name">Nombre del header.</param>
    /// <param name="required">Indica si es obligatorio.</param>
    /// <param name="description">Descripción del header.</param>
    /// <param name="example">Valor de ejemplo.</param>
    private static void AddHeader(OpenApiOperation operation, string name, bool required, string description, string example) =>
        operation.Parameters!.Add(new OpenApiParameter
        {
            Name = name,
            In = ParameterLocation.Header,
            Required = required,
            Description = description,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            Example = JsonValue.Create(example),
        });
}
