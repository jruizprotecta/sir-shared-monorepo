# Acceso a Oracle con SIR.Data.Oracle

`shared/Oracle/SIR.Data.Oracle.csproj` ofrece una API fluida sobre ODP.NET para llamar procedimientos y funciones de
packages desde la capa **Infrastructure** de un microservicio. La API de prueba de la base (Certificaciones) no la usa:
trabaja con datos en memoria y no se conecta a ninguna base de datos.

## Registro en un microservicio

1. Referenciar `shared/Oracle/SIR.Data.Oracle.csproj` desde el proyecto Infrastructure del servicio.
2. Declarar las claves lógicas de sus packages:

```csharp
internal static class OraclePackage
{
    internal static readonly OraclePackageKey StudyCertificates = new(nameof(StudyCertificates));
}
```

3. Configurar esquemas y packages en `appsettings.json` (sin credenciales) y la cadena de conexión fuera del repositorio
   (User Secrets o variable de entorno `ConnectionStrings__Oracle`):

```json
{
  "Execution": { "Mode": "Oracle" },
  "Oracle": {
    "Schemas": { "RentasApp": "ESQUEMA_REAL" },
    "Packages": { "StudyCertificates": { "SchemaKey": "RentasApp", "Name": "PKG_REAL" } },
    "SuccessCode": 0,
    "MessageSize": 4000,
    "MaxCursorRows": 10000
  }
}
```

*(Claves opcionales como `ConfirmedOperations`, `Errors` o `CursorDateFormats` solo se agregan cuando una rutina requiere
guarda previa de confirmación o mapeos específicos por configuración.)*

4. Registrar el adaptador en `Infrastructure/DependencyInjection.cs`:

```csharp
services.AddOracleInfrastructure<IStudyCertificateRepository, StudyCertificateOracleRepository>(
    configuration, OraclePackage.StudyCertificates);
```

Con `Execution:Mode=Demo` (solo permitido en `Development`) se usa la sobrecarga con `IHostEnvironment` y un tercer
tipo genérico, un `IOracleExecutor` simulado propio del servicio. En modo Oracle se agrega la comprobación `oracle`
a `/health/ready`.

5. En el repositorio, resolver las rutinas mediante el catálogo para no fijar nombres físicos en el código:

```csharp
var result = await packages.Bind(oracle)
    .Procedure(OraclePackage.StudyCertificates, "sp_lst_cert_estudio")
    .InVarchar2("p_ivnum_poliza", policyNumber.PadLeft(10, '0'))
    .InNumber("p_innum_orden", beneficiaryOrder)
    .OutCursor("p_occursor")
    .StandardStatus(messageSize: options.MessageSize)
    .ExecuteAsync(cancellationToken);
result.EnsureSuccess(options.SuccessCode);
```

Un código distinto al de éxito produce `OraclePackageException`; el repositorio lo traduce con
`RepositoryOptions.Translate(id, código)`, que devuelve un `Error` del SharedKernel (404, 409, 422 o falla técnica) para
que el handler lo devuelva como `Result`. Las confirmaciones pendientes (`Require`, `RequireMeaning`, etc.) lanzan
`DependencyUnavailableException`, que la API responde como 503 con notificaciones.

## Ejemplo de lectura

Dentro de Infrastructure:

```csharp
var result = await oracle
    .Procedure("PRORV_USERAPP.PKG_API_CERTIFICADO_EST.SP_LST_CERT_ESTUDIO")
    .InVarchar2("p_ivnum_poliza", policyNumber.PadLeft(10, '0'))
    .InNumber("p_innum_orden", beneficiaryOrder)
    .OutCursor("p_occursor")
    .StandardStatus(messageSize: 4000)
    .ExpectStatus(successCode)
    .ReadAsync(
        "p_occursor",
        row => new { PolicyNumber = row.Text("NUM_POLIZA") },
        cancellationToken);
```

`successCode` y el tamaño de salida se confirman contra el package. El estado se comprueba antes de mapear con `ExpectStatus`. Un repositorio completo suele usar `ExecuteAsync`, `EnsureSuccess` y un mapeo explícito de cada columna del cursor.

## Operaciones disponibles

### Tipos C# de entrada y salida

Puedes trabajar con los nombres C# sin escribir `OracleDbType` en cada parámetro. Todos admiten entrada, salida, entrada/salida y retorno de función:

| Tipo C# | Entrada | Salida | Entrada / salida | Retorno |
|---|---|---|---|---|
| `short` / `Int16` | `InInt16` | `OutInt16` | `InOutInt16` | `ReturnInt16` |
| `int` / `Int32` | `InInt32` | `OutInt32` | `InOutInt32` | `ReturnInt32` |
| `long` / `Int64` | `InInt64` | `OutInt64` | `InOutInt64` | `ReturnInt64` |
| `decimal` | `InDecimal` | `OutDecimal` | `InOutDecimal` | `ReturnDecimal` |
| `byte` | `InByte` | `OutByte` | `InOutByte` | `ReturnByte` |
| `float` / `Single` | `InSingle` / `InFloat` | `OutSingle` / `OutFloat` | `InOutSingle` / `InOutFloat` | `ReturnSingle` / `ReturnFloat` |
| `double` | `InDouble` | `OutDouble` | `InOutDouble` | `ReturnDouble` |
| `string` | `InString` | `OutString` | `InOutString` | `ReturnString` |
| `char` | `InCharacter` | `OutCharacter` | `InOutCharacter` | `ReturnCharacter` |
| `bool` | `InBoolean` | `OutBoolean` | `InOutBoolean` | `ReturnBoolean` |
| `DateTime` | `InDateTime` | `OutDateTime` | `InOutDateTime` | `ReturnDateTime` |
| `DateOnly` | `InDateOnly` | `OutDateOnly` | `InOutDateOnly` | `ReturnDateOnly` |
| `DateTimeOffset` | `InDateTimeOffset` | `OutDateTimeOffset` | `InOutDateTimeOffset` | `ReturnDateTimeOffset` |
| `TimeSpan` | `InTimeSpan` | `OutTimeSpan` | `InOutTimeSpan` | `ReturnTimeSpan` |
| `byte[]` | `InBytes` | `OutBytes` | `InOutBytes` | `ReturnBytes` |

Las entradas de tipos valor reciben su versión nullable (`int?`, `decimal?`, etc.) y conservan NULL. Los nombres de parámetros siguen siendo los exactos del package, independientemente del nombre del método C#.

Equivalencias de esta familia:

- `Int16`, `Int32`, `Int64` y `Byte` usan los tipos de enlace homónimos ODP.NET. `decimal` enlaza NUMBER mediante Decimal, con precisión/escala opcionales.
- `float` y `double` enlazan BINARY_FLOAT y BINARY_DOUBLE; son aproximados. Para montos se mantiene decimal.
- `string` enlaza VARCHAR2; `char` enlaza CHAR(1). Para NVARCHAR2, NCHAR o CLOB se usan los métodos Oracle específicos de la sección siguiente.
- `bool` enlaza NUMBER(1,0) con 0/1, para indicadores de los packages; no se declara BOOLEAN nativo. Si el SP usa otra firma o convención, debe usarse un enlace explícito.
- `DateTime` enlaza DATE, que conserva segundos pero no fracciones ni zona horaria. Para TIMESTAMP se usa `InTimeStamp` y sus equivalentes explícitos.
- `DateOnly` enlaza DATE a medianoche; `Get<DateOnly>` extrae la fecha de un DateTime de Oracle y descarta su hora explícitamente.
- `DateTimeOffset` enlaza TIMESTAMP WITH TIME ZONE preservando el offset numérico; `TimeSpan` enlaza INTERVAL DAY TO SECOND.
- `byte` es un valor numérico 0–255; `byte[]` enlaza RAW. `OutBytes`, `InOutBytes` y `ReturnBytes` requieren tamaño. Para archivos grandes se usa BLOB.

La firma real del SP siempre manda: estos métodos no convierten automáticamente un NUMBER(38,0) en un int seguro ni un VARCHAR2 de fecha en DATE.

#### Recuperar OUT e IN OUT como C#

```csharp
short order = result.Get<short>("p_onorden");
int count = result.Get<int>("p_oncantidad");
long id = result.Get<long>("p_onid");
decimal? amount = result.Get<decimal?>("p_onmonto");
byte option = result.Get<byte>("p_onopcion");
string? message = result.Get<string?>("p_ovmensaje");
bool active = result.Get<bool>("p_onactivo");
DateOnly? date = result.Get<DateOnly?>("p_odfecha");
DateTimeOffset? timestamp = result.Get<DateTimeOffset?>("p_odinstante");
byte[]? bytes = result.Get<byte[]?>("p_obdatos");
decimal finalBalance = result.Get<decimal>("p_ionsaldo");
```

`Get<T>` funciona también en cada `OracleRow` del cursor. Un parámetro inexistente se diferencia de uno que existe con NULL. Un entero no nullable rechaza NULL, fracciones y desbordamientos; no redondea ni asigna cero. La lectura bool solo admite bool o números 0/1. No se convierten cadenas numéricas a int automáticamente. Para leer un tipo valor nullable, usar `Get<int?>`, `Get<decimal?>`, etc. Los arrays binarios se devuelven como copias independientes.

Las funciones se declaran con un solo retorno:

```csharp
var result = await oracle.Function("APP.PKG.FN_TOTAL")
    .InInt32("p_inid", 123)
    .ReturnDecimal(precision: 18, scale: 2)
    .StandardStatus()
    .ExpectStatus(successCode)
    .ExecuteAsync(cancellationToken);

decimal? total = result.Get<decimal?>("return_value");
```

Los ejemplos representan firmas ilustrativas. El enlace y comportamiento de cada tipo con los packages instalados debe probarse contra Oracle real.

Los nombres de conveniencia representan tipos de Oracle. **`InNumber` utiliza `OracleDbType.Decimal`, que es el enlace ODP.NET para Oracle `NUMBER`**; no existe un miembro `OracleDbType.Number`.

### Tipos de datos

| Tipo Oracle / enlace | Entrada fluent | Tipo del valor en C# | Salida fluent |
|---|---|---|---|
| `NUMBER(p,s)` → `OracleDbType.Decimal` | `InNumber` o `InDecimal` | `decimal?` | `OutNumber` o `OutDecimal` |
| Enlace entero de 16 bits → `Int16` | `InInt16` | `short?` | `OutInt16` |
| Enlace entero de 32 bits → `Int32` | `InInt32` | `int?` | `OutInt32` |
| Enlace entero de 64 bits → `Int64` | `InInt64` | `long?` | `OutInt64` |
| `BINARY_FLOAT` | `InBinaryFloat` | `float?` | `OutBinaryFloat` |
| `BINARY_DOUBLE` | `InBinaryDouble` | `double?` | `OutBinaryDouble` |
| `VARCHAR2` | `InVarchar2` | `string?` | `OutVarchar2` |
| `NVARCHAR2` | `InNVarchar2` | `string?` | `OutNVarchar2` |
| `CHAR` | `InChar` | `string?` | `OutChar` |
| `NCHAR` | `InNChar` | `string?` | `OutNChar` |
| `DATE` | `InDate` | `DateTime?` | `OutDate` |
| `TIMESTAMP` | `InTimeStamp` | `DateTime?` | `OutTimeStamp` |
| `TIMESTAMP WITH TIME ZONE` | `InTimeStampTZ` | `OracleTimeStampTZ?` | `OutTimeStampTZ` |
| `CLOB` | `InClob` | `string?` | `OutClob` |
| `NCLOB` | `InNClob` | `string?` | `OutNClob` |
| `RAW` | `InRaw` | `byte[]?` | `OutRaw` |
| `BLOB` | `InBlob` | `byte[]?` | `OutBlob` |
| `SYS_REFCURSOR` | Según firma real | Cursor del proveedor | `OutCursor` |

`NUMBER(9,0)` no es lo mismo que el rango de `int` en C#. Si la firma requiere NUMBER con precisión/escala específicas, usar `InNumber(..., precision: 9, scale: 0)`. Elegir `InInt32` o `InInt64` cuando el contrato y rango lo permitan. No tratar Oracle `INTEGER` automáticamente como int32: es un subtipo de NUMBER. Los métodos de conveniencia no certifican que el valor satisfaga restricciones de una tabla; las validaciones de rango y redondeo corresponden al contrato del caso de uso y a Oracle.

`DATE` contiene fecha y hora, sin zona horaria; `TIMESTAMP` agrega fracciones. Para `TIMESTAMP WITH TIME ZONE`, el helper acepta el tipo del proveedor y normaliza salidas a `DateTimeOffset`, conservando el offset (no el identificador de región). Esta conversión y `DateTime` tienen la precisión temporal de .NET. `CLOB`/`NCLOB` se materializan como string y `BLOB`/`RAW` como byte[] antes de cerrar la conexión; la librería no ofrece streaming ni un límite de tamaño LOB.

### NUMBER con precisión y escala

```csharp
var call = oracle.Procedure("APP.PKG.SP_GUARDAR")
    .InNumber("p_inid", 123m, precision: 9, scale: 0)          // NUMBER(9,0)
    .InDecimal("p_inmonto", 1250.75m, precision: 12, scale: 2) // NUMBER(12,2)
    .InNumber("p_intasa", 0.123456m, precision: 10, scale: 6) // NUMBER(10,6)
    .OutNumber("p_ontotal", precision: 18, scale: 2)
    .InOutNumber("p_onsaldo", 100m, precision: 18, scale: 2)
    .StandardStatus();
```

La precisión se declara con `precision` (0–38 según ODP.NET) y la escala con `scale`, ambos opcionales. No se deducen de los prefijos `in`, `iv`, etc. `decimal` no representa todos los NUMBER de 38 dígitos: valores que excedan su rango se rechazan en la normalización; no se convierten a double silenciosamente. El proveedor expone Scale como byte; las escalas negativas de Oracle requieren revisar su representación y binding específicos antes de incorporarlas al contrato. Referencias: [Precision](https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/ParameterPrecision.html) y [Scale](https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/ParameterScale.html).

### Tipo explícito para IN, OUT, IN OUT y retorno

Si prefieres ver directamente `OracleDbType` en la llamada:

```csharp
using Oracle.ManagedDataAccess.Client;

var call = oracle.Procedure("APP.PKG.SP_GUARDAR")
    .In("p_ivnombre", OracleDbType.Varchar2, "Ejemplo", size: 50)
    .In("p_inmonto", OracleDbType.Decimal, 1250.75m, precision: 12, scale: 2)
    .In("p_idfecha", OracleDbType.Date, DateTime.Today)
    .Out("p_occursor", OracleDbType.RefCursor)
    .Out("p_ovmensaje", OracleDbType.Varchar2, size: 4000)
    .InOut("p_insaldo", OracleDbType.Decimal, 100m, precision: 18, scale: 2);

var function = oracle.Function("APP.PKG.FN_NOMBRE")
    .InInt32("p_inid", 123)
    .Return(OracleDbType.Varchar2, size: 100);
```

Las variantes `In`, `Out`, `InOut` y `Return` permiten especificar la enumeración del proveedor; para tipos avanzados se debe verificar compatibilidad y definir su conversión de salida. No implica soporte automático de todos los tipos Oracle. Las salidas e IN OUT de VARCHAR2/NVARCHAR2/CHAR/NCHAR/RAW exigen `size`. No confundir el tamaño del buffer del proveedor con validar la longitud BYTE/CHAR de la columna.

En los SP heredados los indicadores se enlazan como NUMBER 0/1 porque esa es su firma; no se cambian automáticamente a `OracleDbType.Boolean`.

| Método | Uso |
|---|---|
| `Procedure(nombre)` | Procedimiento dentro de un package |
| `Function(nombre)` | Función PL/SQL |
| `InVarchar2`, `InNumber`, `InDate` | Entradas tipadas y nulos |
| `OutCursor`, `OutNumber`, `OutVarchar2`, `OutDate` | Salidas explícitas |
| `InOutNumber`, `InOutVarchar2`, `InOutDate` | Entrada/salida |
| `ReturnNumber`, `ReturnVarchar2`, `ReturnDate` | Retorno de función |
| `StandardStatus` | Añade código y mensaje con nombres configurables |
| `ExpectStatus` | Comprueba el código exitoso confirmado |
| `ExecuteAsync` | Recupera salidas y todos los cursores desconectados |
| `ReadAsync<T>` | Mapea un cursor a objetos tipados |
| `Parameter` | Escape explícito para otros tipos ODP.NET |
| `In`, `Out`, `InOut`, `Return` | Tipo `OracleDbType` explícito y metadata opcional |

Insert, update y delete son procedimientos: se usa la misma construcción fluent. El adaptador decide la operación de negocio; no se clasifica por el número de filas afectadas.

```csharp
var result = await oracle.Function("APP.PKG.FN_VALIDAR")
    .InNumber("p_inid", id)
    .ReturnNumber()
    .StandardStatus()
    .ExpectStatus(successCode)
    .ExecuteAsync(cancellationToken);

var returnValue = result.Number("return_value");
```

El retorno 0 de una función puede ser un dato válido y no un error. Su significado se configura por operación; no se reutiliza automáticamente `p_onnumerror` como booleano.

## Conexiones y transacciones

`OracleExecutor` abre y libera la conexión por ejecución. Siempre usa `BindByName = true`, `CommandType.StoredProcedure`, parámetros explícitos y timeout. No concatena valores de usuario en SQL. Los nombres de rutinas quedan fijados en Infrastructure.

Para varias llamadas bajo una transacción local:

```csharp
await using var session = await executor.BeginTransactionAsync(cancellationToken);
await session.Procedure("APP.PKG.SP_A")
    .InNumber("p_inid", id).StandardStatus().ExpectStatus(successCode)
    .ExecuteAsync(cancellationToken);
await session.Procedure("APP.PKG.SP_B")
    .InNumber("p_inid", id).StandardStatus().ExpectStatus(successCode)
    .ExecuteAsync(cancellationToken);
await session.CommitAsync(cancellationToken);
```

Sin commit, Dispose intenta rollback. Una sesión serializa sus operaciones. Esto no revierte un `COMMIT` interno del package ni constituye una transacción entre microservicios. Si un repositorio ejecuta sus SP individualmente, no hay atomicidad entre guardado y relectura. No hay reintentos automáticos de comandos.

Los cursores se materializan antes de liberar lectores, comandos y conexiones. Un cursor vacío es una lista vacía. Un cursor ausente queda ausente: el adaptador traduce primero el código de error; si hubo éxito sin cursor, se informa incumplimiento de contrato. Se controla el total de filas (`MaxCursorRows`); excederlo produce error sin devolver un resultado parcial. La paginación actual ocurre sobre el resultado completo y no reduce trabajo de Oracle.

`NUMBER` se convierte a decimal, nunca a double para montos. Si excede el rango decimal, se rechaza. Los formatos de fechas del cursor son explícitos: por defecto YYYYMMDD o ISO; otros formatos deben configurarse por operación/columna, sin adivinar DD/MM frente a MM/DD.

## Configuración real

En cada API que use Oracle, configurar `Execution__Mode=Oracle` y además:

```text
ConnectionStrings__Oracle = <secreto administrado fuera del repositorio>
Oracle__SuccessCode = <código exitoso confirmado>
Oracle__MessageSize = <buffer confirmado>
Oracle__ConfirmedOperations__0 = <ID de operación confirmada>
```

Cada confirmación habilita una operación. Antes de hacerlo, revisar la firma real, todos sus tipos, tamaños, privilegios, `COMMIT` y datos devueltos. El código de éxito ficticio 0 solo se asume en Demo.

Configurar códigos de error controlados por operación, por ejemplo en una configuración local externa:

```json
{
  "Oracle": {
    "Errors": {
      "API-115-06": {
        "CODIGO_REAL_CONFIRMADO": {
          "Status": 409,
          "Code": "E-CER-0409",
          "Message": "El certificado entra en conflicto con el estado actual."
        }
      }
    }
  }
}
```

El nombre `CODIGO_REAL_CONFIRMADO` debe sustituirse por el valor numérico real. Un código desconocido no se convierte silenciosamente a éxito. El mensaje técnico (`OraclePackageException.TechnicalMessage`) solo debe registrarse en Debug; el cliente recibe una notificación controlada. Considerar la política de datos sensibles antes de habilitar Debug.

Para funciones se requieren `FunctionMeaningsConfirmed`, `FunctionTrueValues` y `FunctionFalseValues` por ID. Para cursores sin mapeo confirmado se requiere `CursorMappings` con cada alias Oracle y su atributo público (`CursorMapping.Configured`). Para modificaciones cuya firma recibe campos de creación se exige confirmar `UpdateAuditConfirmed`.

Si se validan longitudes en bytes, confirmar el charset real de la base (por ejemplo AL32UTF8) antes de fijar contratos.

Referencias oficiales: [requisitos ODP.NET y .NET 10](https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/InstallSystemRequirements.html), [REF CURSOR](https://docs.oracle.com/en/database/oracle/oracle-database/26/odpnt/featRefCursor.html), [YARP](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/config-files).
