# Seguridad de SIR

## Componentes

| Pieza | Ubicación | Función |
|---|---|---|
| Emisor de tokens | `services/security` | `POST /v1/security/tokens` (client credentials con contrato JSON), discovery y JWKS |
| Validación en APIs | `shared/ServiceDefaults/Security/SIRSecurity.cs` | JWT RS256 contra el JWKS del emisor y una política por permiso (scope) |
| Headers y canal | `shared/ServiceDefaults/Http/StandardHeadersValidator.cs` | X-Correlation-ID, X-Channel-ID, canal del token y usuario de auditoría |
| Permiso por operación | `OperationSecurityAttribute` | `[OperationSecurity("read:recurso")]` o `("write:recurso", isCommand: true)` |
| Gateway | `gateway/Program.cs` y `appsettings.json` | `AuthorizationPolicy` por ruta YARP y las mismas reglas de headers en `/v1` |

## Emisión del token

El caso de uso `IssueTokenHandler` valida, en este orden: canal habilitado → cliente existente, habilitado y sin bloqueo →
canal del cliente igual a `X-Channel-ID` → secreto contra los hashes vigentes (PBKDF2-HMAC-SHA256, 600 000 iteraciones,
comparación en tiempo constante; hasta dos secretos para rotar sin corte) → registro del intento → JWT.

Todo rechazo responde el mismo `401` con `E-PLT-0401`, sin revelar si el cliente existe ni por qué falló. El token
contiene `iss`, `aud` (`sir-api`), `sub` y `client_id` (= client_id), `channel`, `jti`, `scope` (permisos separados por
espacios), `iat`, `nbf` y `exp` (vigencia del cliente entre 5 y 60 minutos), con `kid` en el encabezado.

## Adaptadores por configuración

| Configuración | Development / QA | Production |
|---|---|---|
| `SecurityApi:Store` | `InMemory`: un cliente de `SecurityApi:DevelopmentClient` con secreto en User Secrets; bloqueo de 15 minutos tras 5 fallos | `SqlServer`: `ConnectionStrings:SecurityDb`, procedimientos de clientes, canales y secretos y `database/005` |
| `SecurityApi:Signing:Source` | `Ephemeral`: RSA 2048 en memoria, cambia en cada reinicio | `Certificate`: certificado del almacén de Windows (`Thumbprint`, `StoreName`, `StoreLocation`) |

`InMemory` y `Ephemeral` están prohibidos en Production (`EnvironmentGuardsTests`). Para rotar el certificado de firma:
1) agregar el nuevo en `ValidationCertificates`; 2) pasarlo a `Certificate` y dejar el anterior en `ValidationCertificates`;
3) retirar el anterior cuando hayan expirado sus tokens. Las APIs refrescan el JWKS al recibir un `kid` desconocido.

## Alta de clientes en SQL Server

1. Ejecutar `database/005_create_api_client_scope.sql` (tabla `API_CLIENT_SCOPE` y `sp_get_api_client_scopes`). Requiere
   las tablas `API_CHANNEL`, `API_CLIENT` y `API_CLIENT_SECRET` y sus procedimientos base.
2. Generar el secreto: `dotnet run --project services/security/Api/SIR.Security.Api.csproj -- hash-secret`.
3. Completar `database/006_seed_sir_dev.sql` con la salida (hash, salt y pista) y los permisos, y ejecutarlo.
4. Entregar el secreto en claro por canal seguro; en el repositorio solo se versionan salt y hash.

## Validación en las APIs

- `Security:Enabled=true` es obligatorio en el Gateway y en las APIs de negocio, incluso en Development.
- `Security:Authority` debe ser igual a `SecurityApi:Issuer`; `Security:Audience` es `sir-api`.
- Con la seguridad activa, una acción sin permiso declarado ni `[AllowAnonymous]` responde 403.
- `X-Channel-ID` debe ser BRK, MDX o CORE (`SIR:AllowedChannels`) y coincidir con el claim `channel` del token.
- En comandos (`isCommand: true` o `[RequiresUserId]`), `X-User-ID` es obligatorio (máximo 10 caracteres) y debe ser igual a
  `Security:AuditUsers:<client_id>`.
- `IRequestContext` entrega correlación, canal, usuario de auditoría, `client_id` y token para propagarlos.

## Respuestas de error

| Estado | Código | Causa |
|---|---|---|
| 400 | `E-PLT-0001` | Header estándar ausente o inválido |
| 401 | `E-PLT-0401` | Token ausente, inválido o expirado (`IS-TOKEN-EXPIRED: true`), o credenciales rechazadas |
| 403 | `E-PLT-0403` | Permiso faltante, canal distinto al del token, usuario de auditoría no autorizado u operación sin permiso declarado |
| 503 | `E-PLT-0503` | Base de seguridad u otra dependencia no disponible |

## Antes de producción

- Configurar `Issuer`/`Authority` HTTPS, el certificado de firma y `ConnectionStrings:SecurityDb` fuera del repositorio.
- `SIR:RequireHttps=true` en el punto expuesto (Gateway) y `SIR:EnableApiReference=false` (Production lo fuerza).
- `SIR:CorsOrigins` explícitos para el frontend.
- `Security:AuditUsers` con el usuario técnico de cada cliente que ejecute comandos.
