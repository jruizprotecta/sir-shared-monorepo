# SIR · Base del monorepo

Base oficial del proyecto SIR para la migración Seacsa, diseñada con DDD (Domain-Driven Design) y Arquitectura Hexagonal
(Puertos y Adaptadores). Su objetivo es que cada nueva API se construya sobre los mismos bloques compartidos.

- **DDD** delimita los **contextos delimitados** (*Bounded Contexts*) del negocio y establece un **lenguaje ubicuo**
  compartido, sin compartir entidades de negocio entre microservicios.
- **Arquitectura Hexagonal** aísla el núcleo de negocio (`Domain` y `Application`) de los detalles tecnológicos mediante
  **puertos** e intercambia integraciones externas mediante **adaptadores** (`Api` e `Infrastructure`).

Esta base incluye **.NET 10**, un **Gateway** con YARP, un **Servicio de Seguridad** con emisión y validación de
**tokens de acceso (JWT RS256)**, las **bibliotecas compartidas** (resultados y errores, CQRS ligero, sobres de respuesta,
headers estándar, seguridad, OpenAPI, contrato estricto y acceso a Oracle) y el contexto delimitado de
**Certificaciones** como **API de prueba** con una consulta de **certificados de estudios** respaldada por
**datos simulados en memoria**.

> **API de prueba:** Certificaciones **no se conecta a ninguna base de datos** y solo arranca en `Development`.
> Las clases para bases de datos ya están en la base para que las APIs reales las usen: `SIR.Data.Oracle` (packages
> Oracle) y los adaptadores SQL Server y de certificados del Servicio de Seguridad, que se activan por configuración.
> Ejecutar la base en local no requiere VPN, cliente Oracle ni credenciales de base de datos.

---

## 1. Inicio rápido en Visual Studio

1. Instalar Visual Studio con soporte para **.NET 10** y la carga de trabajo **Desarrollo de ASP.NET y web**.
2. Abrir la solución `Backend/SIR.slnx` y permitir la restauración de paquetes NuGet.
3. En `SIR.Security.Api`, seleccionar **Administrar secretos de usuario** y configurar el secreto descrito en la sección 4.
4. En la solución, seleccionar el perfil de inicio **SIR - Desarrollo en memoria** incluido en `Backend/SIR.slnLaunch`.
5. Si el perfil no aparece, abrir **Configurar proyectos de inicio**, elegir inicio múltiple y marcar **Iniciar** en los tres
   servicios ejecutables: `SIR.Security.Api`, `SIR.Certificaciones.Api` y `SIR.Gateway`. Dejar las bibliotecas y las pruebas sin
   acción de inicio.
6. Compilar la solución con **Ctrl+Mayús+B** y ejecutar con **F5**.
7. Abrir [Scalar en el Gateway](http://127.0.0.1:6100/scalar/v1), solicitar un token de acceso y ejecutar la consulta de la
   sección 5.

Los perfiles locales establecen `ASPNETCORE_ENVIRONMENT=Development`, que carga cada `appsettings.Development.json`.
El **Gateway** abre Scalar en el navegador; los demás servicios ejecutables inician sin abrir ventanas adicionales.
Si Scalar carga antes de que terminen de arrancar los servicios internos, esperar unos segundos y repetir la solicitud.

| Servicio | URL local | Responsabilidad |
|---|---|---|
| **Gateway** (`SIR.Gateway`) | `http://127.0.0.1:6100` | Punto de entrada HTTP, validación de token, permiso y headers, y publicación de Scalar |
| **Servicio de Certificaciones** (`SIR.Certificaciones.Api`) | `http://127.0.0.1:6103` | API de prueba: certificados de estudios con datos simulados en memoria |
| **Servicio de Seguridad** (`SIR.Security.Api`) | `http://127.0.0.1:6105` | Autenticación de clientes de API, emisión de tokens de acceso (JWT) y claves públicas |

Cada servicio expone `/health` y `/health/live` (proceso disponible) y `/health/ready` (dependencias con etiqueta `ready`,
por ejemplo Oracle o la base de seguridad cuando se configuran). Los puertos `6100`, `6103` y `6105` permiten ejecutar
**SIR** en paralelo sin conflictos con otros servicios locales.

## 2. Organización de carpetas

```text
sir-shared-monorepo/
├── README.md
├── .editorconfig
├── .gitignore
├── Frontend/
│   └── README.md
└── Backend/
    ├── SIR.slnx · SIR.slnLaunch · global.json · NuGet.config
    ├── Directory.Build.props · Directory.Packages.props · .dockerignore
    ├── shared/                                 ← bloques compartidos (BuildingBlocks)
    │   ├── SharedKernel/                       ← sin ASP.NET ni bases de datos
    │   │   ├── Results/      Result, Result<T>, Error, ErrorType, ErrorCodes
    │   │   ├── Pagination/   PageRequest, PagedList<T>
    │   │   ├── Context/      IRequestContext
    │   │   ├── Exceptions/   DependencyUnavailableException, DependencyTimeoutException
    │   │   ├── Time/         LimaTime
    │   │   └── Data/         LegacyFormats, SourceColumnAttribute
    │   ├── Application/                        ← CQRS ligero
    │   │   └── Messaging/    IQuery, ICommand, IQueryHandler, ICommandHandler, IRequestDispatcher, AddSIRHandlers
    │   ├── ServiceDefaults/                    ← base HTTP de todos los procesos
    │   │   ├── Api/          ApiControllerBase, ItemEnvelope, ListEnvelope, NotificationEnvelope
    │   │   ├── Errors/       NotificationFactory, GlobalExceptionHandler
    │   │   ├── Hosting/      AddSIRServiceDefaults/UseSIRServiceDefaults, SIRJson, SIROptions
    │   │   ├── Http/         StandardHeaders, CorrelationId, HttpRequestContext, StandardHeadersFilter/Validator
    │   │   ├── OpenApi/      SIROpenApi (OpenAPI 3.1 por servicio)
    │   │   └── Security/     SIRSecurity (JWT RS256 + scopes), SecurityOptions, OperationSecurityAttribute
    │   ├── Api/                                ← reglas de APIs de negocio y Gateway
    │   │   └──               AddSIRApi/UseSIRApi, StrictContractAttribute, IsoDateOnlyModelBinder
    │   └── Oracle/                             ← SIR.Data.Oracle (no la usa la API de prueba)
    │       └──               OracleCall (fluida), OracleExecutor, OracleSession, OraclePackageCatalog,
    │                         OracleResult, RepositoryOptions, CursorMapping, AddOracleInfrastructure
    ├── gateway/
    │   ├── Controllers/ApiCatalogController.cs · Program.cs
    │   ├── appsettings.json · appsettings.Development.json · deploy/Dockerfile
    ├── services/
    │   ├── certificaciones/                    ← API de prueba (memoria)
    │   │   ├── Api/          Controllers, Contracts (Requests/Responses), ContractMappings, Program
    │   │   ├── Application/  Queries/ListStudyCertificates (consulta + handler), Ports, DependencyInjection
    │   │   ├── Domain/       StudyCertificate
    │   │   ├── Infrastructure/ Adapters/InMemory, DependencyInjection
    │   │   └── deploy/Dockerfile
    │   └── security/
    │       ├── Api/          Controllers (Security, Discovery), Contracts, SecretTool, Program
    │       ├── Application/  Domain/ApiClient, Features/Tokens/IssueToken, Ports
    │       ├── Infrastructure/ InMemory, SqlServer, Crypto (PBKDF2), Signing (certificado o efímera)
    │       ├── database/     005_create_api_client_scope.sql, 006_seed_sir_dev.sql
    │       └── deploy/Dockerfile
    ├── tests/
    │   ├── Certificaciones/                    ← xUnit: IRequestDispatcher y API demo en memoria
    │   └── Security/                           ← xUnit: caso de uso, guardas de ambiente y endpoint HTTP
    ├── dev/compose.yaml                        ← ejecución local con contenedores
    ├── catalog/openapi.json                    ← contrato agregado que publica el Gateway
    └── docs/
        ├── ORACLE-FLUENT.md · SEGURIDAD.md
        └── architecture/certificaciones-components.svg
```

`Frontend/` queda reservado hasta definir su tecnología y no forma parte de la compilación .NET.
Visual Studio y .NET generan `bin/`, `obj/` y `.vs/` al compilar; estas carpetas están excluidas de Git.
`.backup/` guarda respaldos locales y también está excluida.

### Carpetas de solución en Visual Studio

```text
SIR
├── BuildingBlocks
│   ├── SIR.SharedKernel · SIR.ServiceDefaults · SIR.Api.Common · SIR.Application.Common · SIR.Data.Oracle
├── Gateway
│   └── SIR.Gateway
├── Services
│   ├── Certificaciones
│   │   └── SIR.Certificaciones.Api · .Application · .Domain · .Infrastructure
│   └── Security
│       └── SIR.Security.Api · .Application · .Infrastructure
└── Tests
    ├── SIR.Certificaciones.Tests
    └── SIR.Security.Tests
```

`BuildingBlocks` agrupa proyectos ubicados físicamente en `Backend/shared/`. Las carpetas de solución organizan la vista
del IDE; no crean carpetas físicas ni cambian referencias. Si la solución estaba abierta cuando cambió el archivo,
aceptar su recarga o cerrar y volver a abrir la solución.

### Dependencias entre bibliotecas

| Proyecto | Depende de | Lo usan |
|---|---|---|
| `SIR.SharedKernel` | Nada | Todas las capas |
| `SIR.Application.Common` | SharedKernel | `Application` de cada servicio |
| `SIR.ServiceDefaults` | SharedKernel, ASP.NET Core, OpenAPI, Scalar, JwtBearer | Todo proceso HTTP |
| `SIR.Api.Common` | ServiceDefaults, Application.Common | `Api` de cada servicio de negocio y Gateway |
| `SIR.Data.Oracle` | SharedKernel, ODP.NET | `Infrastructure` de los servicios que usan Oracle |

## 3. Arquitectura hexagonal y componentes

![Componentes del servicio Certificaciones](Backend/docs/architecture/certificaciones-components.svg)

| Componente | Responsabilidad | Dependencias de proyecto |
|---|---|---|
| **Api** | Adaptador de entrada: controladores (`ApiControllerBase`), contratos HTTP, mapeos con Mapperly | `Application`, `Infrastructure`, `SIR.Api.Common` |
| **Application** | Consultas y comandos con sus handlers; puertos de salida | `Domain`, `SIR.Application.Common` |
| **Domain** | Modelo propio del contexto delimitado | Ninguna (opcionalmente `SIR.SharedKernel`) |
| **Infrastructure** | Adaptadores de salida que implementan los puertos (memoria, Oracle, SQL Server) | `Application` y, si aplica, `SIR.Data.Oracle` |
| **Gateway** | Borde HTTP: YARP, token, permiso, headers estándar y Scalar | `SIR.Api.Common`; sin referencias a servicios de negocio |

Los **contratos HTTP** viven **dentro de `Api`** (`Api/Contracts`). El núcleo (`Domain` y `Application`) no depende de
contratos HTTP, ASP.NET Core, configuración ni almacenamiento, y **no se comparten entidades de negocio entre contextos**.
`Api` referencia `Infrastructure` únicamente para registrar el adaptador concreto en `Program.cs` (*punto de composición*).

**Errores sin excepciones.** Un handler devuelve `Result<T>`; los errores esperados viajan como `Error` con su
`ErrorType` y `ApiControllerBase.Match` los traduce a HTTP y al sobre de notificaciones:

| `ErrorType` | HTTP | Ejemplo de código |
|---|---|---|
| `Validation` | 400 | `E-CER-0001` |
| `Unauthorized` | 401 | `E-PLT-0401` |
| `Forbidden` | 403 | `E-PLT-0403` |
| `NotFound` | 404 | `ErrorCodes.NotFound("CER")` → `E-CER-0404` |
| `Conflict` | 409 | `E-CER-0409` |
| `BusinessRule` | 422 | `ErrorCodes.StoredProcedure("CER", 6)` → `E-CER-SP6` |
| `Failure` | 500 | `E-PLT-0500` |

Las excepciones quedan para fallos técnicos: `DependencyUnavailableException` → 503, `DependencyTimeoutException` → 504 y
cualquier otra → 500, siempre con un mensaje genérico (`GlobalExceptionHandler`), sin detalles técnicos ni de Oracle.

Flujo de una consulta de **certificados de estudios**:

```text
Scalar / Cliente de API
  → Gateway: valida token de acceso (JWT), permiso de la ruta, X-Correlation-ID, X-Channel-ID y canal del token
  → CertificacionesController (adaptador de entrada): contrato estricto, ruta, headers, permiso e IRequestDispatcher
  → ListStudyCertificatesHandler (caso de uso): valida y coordina la operación → Result<T>
  → IStudyCertificateRepository (puerto de salida)
  → CertificacionesRepository (adaptador en memoria): consulta datos simulados
  → StudyCertificate (dominio) → Mapperly → StudyCertificateResponse → OkList → ListEnvelope → JSON
```

La seguridad conserva el caso de uso de emisión de tokens: PBKDF2-HMAC-SHA256 con 600 000 iteraciones, firma RS256,
claims de cliente/canal/permisos y validación mediante discovery/JWKS. El detalle está en
[docs/SEGURIDAD.md](Backend/docs/SEGURIDAD.md).

## 4. Configuración y User Secrets

Cada servicio separa la configuración segura para cualquier ambiente (`appsettings.json`) de la local
(`appsettings.Development.json`). Los servicios ejecutables comparten `UserSecretsId=sir-local-secrets`.

En Visual Studio, hacer clic derecho en **SIR.Security.Api → Administrar secretos de usuario** y guardar:

```json
{
  "SecurityApi:DevelopmentClient:ClientSecret": "REEMPLAZAR_POR_UN_SECRETO_LOCAL_ALEATORIO"
}
```

Reemplazar el valor completo por una cadena aleatoria de **32 a 200 caracteres**. El marcador de ejemplo se rechaza al iniciar.
Para generar un secreto sin escribirlo en el historial de PowerShell, esta instrucción lo coloca en el portapapeles:

```powershell
$sirBytes = New-Object byte[] 32
$sirGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $sirGenerator.GetBytes($sirBytes)
    Set-Clipboard -Value ([Convert]::ToBase64String($sirBytes))
}
finally {
    $sirGenerator.Dispose()
    [Array]::Clear($sirBytes, 0, $sirBytes.Length)
}
```

Guardar el archivo y reiniciar `SIR.Security.Api`. El archivo se almacena fuera del repositorio en
`%APPDATA%\Microsoft\UserSecrets\sir-local-secrets\secrets.json`, se carga solo en `Development` y **no cifra** los valores.
No agregar secretos, cadenas de conexión ni tokens a Git, al README ni a capturas compartidas. Las variables de entorno
sobrescriben la configuración usando `__` como separador, por ejemplo `SecurityApi__DevelopmentClient__ClientSecret`.

### Secciones de configuración

| Sección | Dónde | Contenido |
|---|---|---|
| `Security` | Gateway y APIs | `Enabled`, `Authority` (= `SecurityApi:Issuer`), `Audience` (`sir-api`), `ClockSkewSeconds`, `AuditUsers` (usuario técnico por `client_id` para comandos) |
| `SIR` | Todos | `AllowedChannels` (BRK, MDX, CORE), `CorsOrigins` (sin `*`), `EnableApiReference` (Scalar; siempre apagado en Production), `RequireHttps`, `TokenUrl` |
| `SecurityApi` | Seguridad | `Issuer`, `Audience`, `Store` (`InMemory` o `SqlServer`), `Signing:Source` (`Ephemeral` o `Certificate`), `DevelopmentClient` |
| `ReverseProxy` | Gateway | Rutas YARP con `AuthorizationPolicy` = permiso, y destinos |
| `Execution`, `Oracle`, `ConnectionStrings:Oracle` | APIs con Oracle | Ver [docs/ORACLE-FLUENT.md](Backend/docs/ORACLE-FLUENT.md) |

El Gateway y las APIs de negocio exigen `Security:Enabled=true` incluso en `Development`. `InMemory` y `Ephemeral` del
Servicio de Seguridad están prohibidos en `Production`; ahí se usan `SqlServer` (`ConnectionStrings:SecurityDb`) y un
certificado del almacén de Windows. El cliente local de `Development` está en
`Backend/services/security/Api/appsettings.Development.json`:

```json
{
  "SecurityApi": {
    "DevelopmentClient": {
      "ClientId": "sir-local-client",
      "ChannelId": "CORE",
      "AccessTokenTtlMinutes": 30,
      "Scopes": ["read:study-certificates"]
    }
  }
}
```

## 5. Ejecutar la consulta base desde Scalar

Abrir [Scalar en el Gateway](http://127.0.0.1:6100/scalar/v1). El menú muestra **Obtener token de acceso** y
**Listar certificados de estudios**. El fragmento `#tag/...` de la dirección es navegación interna de Scalar.

### Obtener token de acceso

Seleccionar **Seguridad → Obtener token de acceso → Test Request** y enviar:

```http
POST http://127.0.0.1:6100/v1/security/tokens
Content-Type: application/json
X-Correlation-ID: f09e8c90-6118-41e8-9b43-220e46bc1fd2
X-Channel-ID: CORE
```

```json
{
  "client_id": "sir-local-client",
  "client_secret": "EL_MISMO_VALOR_GUARDADO_EN_USER_SECRETS"
}
```

La respuesta `200 OK` incluye `data.access_token`, `data.token_type`, `data.expires_in`, `data.expires_at` y `data.scope`.
El `client_secret` se envía únicamente al endpoint de emisión de tokens; el resto de operaciones se autentica con el token.

### Listar certificados de estudios

Seleccionar **Certificaciones → Listar certificados de estudios** e ingresar:

| Parámetro | Valor |
|---|---|
| `policy_number` (número de póliza) | `0000000001` |
| `beneficiary_order` (número de orden del beneficiario) | `1` |
| `page_number` / `limit_records` (opcionales) | Por defecto `1` y `50` (máximo `200`) |
| `X-Correlation-ID` (identificador de correlación) | Un UUID válido; si no se envía, se genera |
| `X-Channel-ID` (canal) | `CORE` (debe coincidir con el canal del token) |
| Token de acceso (`BearerAuth`) | El valor de `data.access_token`, sin comillas |

```http
GET http://127.0.0.1:6100/v1/policies/0000000001/beneficiaries/1/study-certificates
Authorization: Bearer <JWT>
X-Correlation-ID: fa89f9ed-4108-4299-bd70-776791862b47
X-Channel-ID: CORE
```

Respuesta esperada (`200 OK`):

```json
{
  "data": [
    {
      "certificate_id": 1001,
      "policy_number": "0000000001",
      "beneficiary_order": 1,
      "institution_name": "Instituto de ejemplo SIR",
      "start_date": "2026-03-01",
      "end_date": "2026-07-31",
      "status": "Registered"
    },
    {
      "certificate_id": 1002,
      "policy_number": "0000000001",
      "beneficiary_order": 1,
      "institution_name": "Instituto de ejemplo SIR",
      "start_date": "2026-08-01",
      "end_date": "2026-12-31",
      "status": "Registered"
    }
  ],
  "meta": { "pagination": { "current_page": 1, "items_per_page": 2, "total_items": 2, "total_pages": 1 } },
  "links": {
    "self": "/v1/policies/0000000001/beneficiaries/1/study-certificates?page_number=1&limit_records=2",
    "next": null,
    "previous": null
  }
}
```

Todos los registros son **datos simulados en memoria**. Sin coincidencias devuelve `200 OK` con `"data": []`.
Un `beneficiary_order` igual a cero, negativo o no numérico devuelve `400 Bad Request`; un parámetro de consulta no
declarado también. Los errores siempre usan este formato:

```json
{
  "notifications": [
    {
      "category": "BAD REQUEST",
      "code": "E-PLT-0001",
      "message": "El header X-Channel-ID es obligatorio. Valores permitidos: BRK, MDX, CORE.",
      "action": "Corrija los datos enviados y reintente.",
      "timestamp": "2026-11-30T22:00:00+00:00",
      "uuid": "fa89f9ed-4108-4299-bd70-776791862b47",
      "severity": "E"
    }
  ]
}
```

En Postman se utilizan la misma URL, cabeceras y cuerpo JSON, con **Authorization → Bearer Token**.

## 6. Crear una nueva operación o una nueva API

### Nueva operación en un servicio existente

Ejemplo: obtener un **certificado de estudios** por identificador en **Certificaciones**.

1. `Api/Contracts/Requests`: contrato de entrada (`GetStudyCertificateRequest`) validado con *Data Annotations*.
2. `Api/Contracts/Responses`: contrato de respuesta, con propiedades C# en `PascalCase` (el JSON sale en `snake_case`).
3. `Application/Ports`: ampliar el puerto de salida usando modelos propios de `Domain`.
4. `Application/Queries` (o `Commands`): declarar la consulta `record ...Query : IQuery<T>` y su handler
   `internal sealed class ...Handler : IQueryHandler<...Query, T>` que devuelve `Result<T>`.
   `AddSIRHandlers` registra el handler y `IRequestDispatcher` automáticamente.
5. `Infrastructure`: implementar el método en el adaptador (en la API de prueba, `Adapters/InMemory`).
6. `Api/ContractMappings.cs`: agregar el mapeo de Mapperly. `Api/Controllers`: agregar la acción en un controlador que
   herede de `ApiControllerBase`, despachar mediante `IRequestDispatcher` (`QueryAsync`/`SendAsync`), declarar
   `[OperationSecurity("read:...")]` (o `isCommand: true` para comandos auditados, que exigen `X-User-ID`) y responder
   con `Match(result, value => OkItem(...))`, `OkList`, `OkPage` o `MatchNoContent`.
7. `Backend/gateway/appsettings.json`: declarar la ruta con su `AuthorizationPolicy` (el permiso) y actualizar
   `Backend/catalog/openapi.json`. Asignar el permiso al cliente (`Scopes` en Development o `database/006` en SQL Server).
8. Compilar, iniciar el perfil **SIR - Desarrollo en memoria** y probar desde Scalar.

### Nueva API (nuevo contexto delimitado)

1. Crear `Backend/services/<contexto>/{Api,Application,Domain,Infrastructure}` copiando la estructura de Certificaciones.
2. Referencias: `Api` → `Application`, `Infrastructure`, `shared/Api`; `Application` → `Domain`, `shared/Application`;
   `Infrastructure` → `Application` y, si usa Oracle, `shared/Oracle`.
3. `Program.cs` en cuatro pasos: `builder.AddSIRApi("SIR · <Contexto>")`, registrar Application e Infrastructure,
   `app.UseSIRApi()` y `await app.RunAsync()`.
4. `appsettings.json` con `Security` (`Enabled: true`) y `SIR`; `appsettings.Development.json` con la `Authority` local;
   `Properties/launchSettings.json` con un puerto libre (`61xx`); `deploy/Dockerfile`.
5. Agregar los proyectos a `Backend/SIR.slnx`, el destino y las rutas al Gateway, el perfil a `SIR.slnLaunch` y el servicio a
   `dev/compose.yaml`.
6. Elegir el ámbito de sus códigos de error (por ejemplo `POL`, `PAY`, `RET`) y usar `E-<ÁMBITO>-<nnnn>`.

Para depurar la consulta actual, colocar puntos de interrupción en `CertificacionesController.ListAsync` (`Api`),
`ListStudyCertificatesHandler.HandleAsync` (`Application`) y `CertificacionesRepository.ListAsync` (`Infrastructure`).
Cada servicio publica su propio OpenAPI en `/openapi/v1.json` y Scalar en `/scalar/v1` cuando `SIR:EnableApiReference`
lo permite; el **catálogo agregado del Gateway** (`Backend/catalog/openapi.json`) se mantiene de forma explícita.

## 7. Convenciones del código

- Usar **Controllers** que hereden de `ApiControllerBase`; contratos HTTP en `Api/Contracts`; nunca exponer `Domain`.
- Casos de uso como **consultas y comandos con handlers** que devuelven `Result`/`Result<T>`; sin excepciones para
  errores esperados y sin MediatR.
- Declarar en cada acción `[OperationSecurity("<acción>:<recurso>")]`; con la seguridad activa, una acción sin permiso ni
  `[AllowAnonymous]` responde 403. Usar `[StrictContract]` en los controladores de negocio.
- Emplear nombres funcionales en inglés alineados al lenguaje ubicuo; prefijo `SIR` en los *namespaces*.
- Propiedades de `record` en `PascalCase`, parámetros y variables locales en `camelCase`, campos JSON en `snake_case`.
- Usar **Mapperly** para los mapeos entre dominio y contratos.
- Indentación C# de 4 espacios, máximo 140 caracteres por línea de código y 120 en documentación XML.
- Documentar **métodos y funciones** (`public`, `internal` y `private`) con `<summary>` explícito y `<param>` claros, sin
  `<inheritdoc />` y **sin `<summary>` en `class`, `interface`, `record`, `struct`, propiedades ni constantes**; en `enum`
  y sus valores se conserva `<summary>` cuando aporta una aclaración necesaria (por ejemplo códigos HTTP o formatos).
  Dejar una línea en blanco antes de cada bloque de comentarios XML y abrir y cerrar `<summary>` en líneas separadas.
- Versiones de paquetes centralizadas en `Backend/Directory.Packages.props` (con *transitive pinning*), generación de XML
  habilitada con `CS1591` excluido (para exigir XML válido en métodos sin obligar cabeceras en tipos) y advertencias
  tratadas como errores. Los proyectos de pruebas no generan documentación XML.

```csharp
public required int BeneficiaryOrder { get; init; }

/// <summary>
/// Consulta los certificados de estudios correspondientes a la póliza y al beneficiario.
/// </summary>
/// <param name="policyNumber">Número de póliza que se desea consultar.</param>
/// <param name="beneficiaryOrder">Número de orden positivo del beneficiario.</param>
/// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
```

## 8. Compilación, pruebas y contenedores

Desde la carpeta `Backend`:

```powershell
dotnet restore SIR.slnx
dotnet build SIR.slnx -c Release
dotnet test SIR.slnx
```

Para ejecutar los tres servicios sin Visual Studio, abrir tres terminales en `Backend`:

```powershell
dotnet run --project services/security/Api/SIR.Security.Api.csproj --launch-profile Security
```

```powershell
dotnet run --project services/certificaciones/Api/SIR.Certificaciones.Api.csproj --launch-profile Certificaciones
```

```powershell
dotnet run --project gateway/SIR.Gateway.csproj --launch-profile Gateway
```

Con Docker, desde `Backend`: `SIR_CLIENT_SECRET=<secreto> docker compose -f dev/compose.yaml up --build`
(el Gateway queda en `http://127.0.0.1:6100`).

Para dar de alta un secreto de un cliente en SQL Server sin endpoint de administración:

```powershell
dotnet run --project services/security/Api/SIR.Security.Api.csproj -- hash-secret
```

`Backend/global.json` requiere **.NET 10** y admite bandas de características posteriores. NuGet requiere acceso de red
al origen configurado para restaurar y auditar paquetes.

## 9. Resolución de problemas

| Síntoma | Comprobación / acción recomendada |
|---|---|
| `SIR.Security.Api` no inicia por secreto faltante o inválido | Configurar `SecurityApi:DevelopmentClient:ClientSecret` en User Secrets (32 a 200 caracteres) y reiniciar |
| Una API o el Gateway no inician por `Security:Enabled` o `Security:Authority` | Verificar `appsettings.Development.json` y `ASPNETCORE_ENVIRONMENT=Development` |
| `SIR.Certificaciones.Api` no inicia fuera de Development | Es la API de prueba en memoria; solo se admite en `Development` |
| `401` con `E-PLT-0401` al consultar | Solicitar un token vigente y enviarlo en `Authorization: Bearer <JWT>`; `IS-TOKEN-EXPIRED: true` indica expiración |
| `401` al solicitar token | Revisar `client_id`, `client_secret` y `X-Channel-ID`; tras 5 intentos fallidos el cliente se bloquea 15 minutos |
| `403` con `E-PLT-0403` | Verificar el permiso en el token, que `X-Channel-ID` coincida con el canal del token y, en comandos, `X-User-ID` y `Security:AuditUsers` |
| `400` con `E-PLT-0001` | Revisar `X-Correlation-ID` (UUID) y `X-Channel-ID` (BRK, MDX o CORE) |
| `400` con `E-PLT-0002` o `E-PLT-0003` | Revisar parámetros de ruta y consulta, tipos y campos JSON; no se admiten campos ni parámetros no declarados |
| `503` con `E-PLT-0503` | Comprobar que los servicios están ejecutándose y responden en `/health`; con bases de datos, revisar `/health/ready` |
| Un token deja de validar tras reiniciar el Servicio de Seguridad | Solicitar un nuevo token; la clave `Ephemeral` cambia en cada reinicio |
| Puerto ocupado o cambio de puertos | Actualizar de forma consistente `launchSettings.json`, destinos YARP y `Authority`/`Issuer` |
| Error de restauración o auditoría NuGet | Revisar red, proxy y acceso al origen NuGet; no desactivar la auditoría para ocultar el fallo |
| Solo inicia un servicio | Seleccionar el perfil **SIR - Desarrollo en memoria** o configurar los tres servicios como inicio múltiple |

El bloqueo por intentos fallidos, los datos simulados y la clave RSA `Ephemeral` viven únicamente en el proceso local.

## 10. Referencias

- [Acceso a Oracle con SIR.Data.Oracle](Backend/docs/ORACLE-FLUENT.md)
- [Generación de reportes PDF y HTML con SIR.Reporting](Backend/docs/REPORTING.md)
- [ADR-001: Motor transversal de reportes PDF en .NET 10](Backend/docs/ADR-001-MOTOR-GENERACION-REPORTES-PDF.md)
- [Seguridad: tokens, permisos, canales y auditoría](Backend/docs/SEGURIDAD.md)
- [Contrato OpenAPI del Gateway](Backend/catalog/openapi.json)
- [Diagrama de componentes editable en SVG](Backend/docs/architecture/certificaciones-components.svg)
- [Configurar varios proyectos de inicio en Visual Studio](https://learn.microsoft.com/en-us/visualstudio/ide/how-to-set-multiple-startup-projects)
- [User Secrets en ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0)
