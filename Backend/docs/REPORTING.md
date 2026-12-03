# Guía de Uso: Motor Transversal de Reportes (`SIR.Reporting`)

`SIR.Reporting` (`Backend/shared/Reporting/SIR.Reporting.csproj`) es el bloque transversal 100% Open Source (**MIT / BSD-2-Clause, costo $0**) que permite a cualquier microservicio de SIR generar reportes **PDF** y **Vistas Previas HTML5/CSS + SVG** directamente a partir de sus propios DTOs en memoria, reemplazando los archivos `.rpt` y `.ttx` legados.

---

## 1. Integración en un Microservicio Nuevo (en 4 pasos)

### Paso 1: Referenciar `SIR.Reporting` únicamente en `Infrastructure`
Respetando la arquitectura hexagonal, **`Domain` y `Application` nunca referencian `SIR.Reporting`**:

```xml
<!-- services/<servicio>/Infrastructure/SIR.<Servicio>.Infrastructure.csproj -->
<ProjectReference Include="../../../shared/Reporting/SIR.Reporting.csproj" />
```

### Paso 2: Registrar el servicio en `Infrastructure/DependencyInjection.cs`
```csharp
services.AddSIRReporting(configuration);
```

### Paso 3: Definir un puerto propio en `Application/Ports/` y llamarlo desde tu `IQueryHandler`
Consulta el ejemplo real en `services/certificaciones/`:
- Puerto en `Application`: `services/certificaciones/Application/Ports/IStudyCertificatesReportRenderer.cs`
- Handler CQRS: `services/certificaciones/Application/Queries/GenerateStudyCertificatesReport.cs`
- Adaptador en `Infrastructure`: `services/certificaciones/Infrastructure/Adapters/Reporting/CertificacionesReportRenderer.cs`
- Definición declarativa versionada: `services/certificaciones/Infrastructure/Adapters/Reporting/Definitions/PP_RPT_ANTCERTIFICADO.v1.report.json`

### Paso 4: Exponer el endpoint en el controlador (vía `IRequestDispatcher`)
```csharp
[HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/report")]
[OperationSecurity("read:study-certificates")]
public async Task<IActionResult> DownloadReportAsync(
    [FromRoute] ListStudyCertificatesRequest request,
    [FromQuery(Name = "format")] string? format,
    [FromQuery(Name = "engine")] string? engine,
    CancellationToken cancellationToken)
{
    var result = await dispatcher.QueryAsync(
        new GenerateStudyCertificatesReportQuery(
            request.PolicyNumber,
            request.BeneficiaryOrder,
            format ?? "pdf",
            engine,
            CorrelationId.Get(HttpContext)),
        cancellationToken);

    return Match(result, file => File(file.Content, file.ContentType, file.FileName));
}
```

---

## 2. Dos Formas de Crear un Reporte (Sin `.TTX` en Disco)

### Modo A — Auto-Esquema en Memoria (`GenerateAutoAsync`, reemplazo inmediato del `.ttx`)
Ideal para crear un reporte tabular en 2 minutos a partir de cualquier colección `IReadOnlyList<TDto>` obtenida de `SIR.Data.Oracle`:

```csharp
var result = await reportGenerator.GenerateAutoAsync(
    reportCode: "PP_RPT_CONTABLEDETPAGREG",
    title: "Detalle Contable de Pagos Regulares",
    items: rowsFromOracleCursor,
    parameters: filtros,
    format: ReportOutputFormat.Pdf,
    correlationId: correlationId,
    cancellationToken: cancellationToken);
```

`AutoSchemaBuilder` inspecciona las propiedades del DTO (y `SourceColumnAttribute`) aplicando las convenciones de SEACSA:
- `MTO_*` / `IMP_*` / `decimal`: Moneda alineada a la derecha (`#,##0.00`) con **suma total automática**.
- `FEC_*` / `DateOnly` / `DateTime`: Fecha `dd/MM/yyyy` (convierte automáticamente cadenas Oracle `YYYYMMDD` e ISO).
- `PER_*` / `NUM_PER*`: Periodo `YYYY-MM`.
- `COD_*` / `NUM_*` / `IND_*` / `EST_*`: Código centrado.
- Más de 8 columnas cambia automáticamente a orientación **Horizontal (`Landscape`)**.

### Modo B — Definición Declarativa Versionada (`.v1.report.json`) y 6 Temas Reales
`SIR.Reporting` incluye los **6 temas visuales reales** relevados de los 80 PDFs oficiales de Protecta Security / SEACSA (sin temas modernos ficticios):
- **`seacsa_classic`**: Times New Roman B/N, compañía/división arriba izquierda, título subrayado, `Fecha`/`Pág. 1/N` arriba derecha, tablas con borde negro / `additional_tables` (multi-tabla) / `section_boxes` / `group_summary_cards`, pie `Sistema Previsional / Subsistema`.
- **`protecta_formal`**: Arial + logo configurable (`logo_position`: `left` en Endosos, `right` en Pólizas con `Logo-Protecta-Bice.png`, o `none` en hojas preimpresas), cajas numeradas sin cuadrícula interior (`1.- Antecedentes`), párrafos legales y firma.
- **`protecta_letter`**: Arial + logo arriba derecha (o `none` en constancias/certificados sobre hoja membretada), sello `URGENTE / Area de Operaciones`, destinatario, separador punteado, tabla y firma.
- **`sbs_regulatory`**: Times New Roman compacto horizontal, tabla B/N con doble fila de cabecera (`/2../16`) y notas legales `/1` a `/16` al pie.
- **`protecta_memo`**: Memorándum interno (`MEMORANDUM N° ...`, bloque `De / Para / Fecha / Motivo` con línea horizontal, párrafos, tabla clave-valor, `Atentamente,` y firma a la derecha).
- **`protecta_form`**: Formulario oficial (título subrayado, encabezados en barra negra con texto blanco `Parte I / Parte II`, casillas checkbox `[x]`/`[ ]`, cuadrículas de campos y cuadro de 3 cajas Firma / Huella Digital / Ejecutivo).

Para reportes corporativos guarda un archivo `.v1.report.json` dentro de `Infrastructure/Adapters/Reporting/Definitions/` y regístralo como `EmbeddedResource` (consulta los 10 ejemplos completos en `tests/Reporting/RealReportReplicasTests.cs`). Si el reporte tiene varias tablas en la misma hoja, decláralas en `additional_tables` y pasa sus datasets mediante el parámetro opcional `additionalDatasets` de `IPdfReportGenerator.GenerateAsync(...)`.

También puedes autogenerar el JSON inicial a partir de cualquiera de los archivos `.TTX` heredados usando:
```csharp
var definition = TtxSchemaImporter.ImportFromFile(@"...\Reportes\Estructura\PP_RPT_CONTABLEDETPAGREG.TTX");
var json = definition.ToJson();
```

### Modo C — Plantilla 100% Personalizada (`ICustomReportTemplate`)
Si un reporte tiene una diagramación excepcional que no se expresa con bloques secuenciales, implementa `ICustomReportTemplate` en `Infrastructure/Adapters/Reporting/` y regístrala en DI (`services.AddSingleton<ICustomReportTemplate, ...>()`). `SIR.Reporting` la despacha por `ReportCode` conservando automáticamente guardrails, métricas y correlación.

---

## 3. Configuración Opcional (`appsettings.json`)

```json
"Reporting": {
  "DefaultEngine": "MigraDoc",
  "LightRowThreshold": 1500,
  "MaxSyncRows": 10000,
  "MaxConcurrentLightReports": 20,
  "MaxConcurrentHeavyReports": 4,
  "RenderTimeoutSeconds": 30,
  "GotenbergBaseUrl": "",
  "FallbackToMigraDocWhenGotenbergUnavailable": true,
  "GotenbergPdfAFormat": "PDF/A-2b",
  "CustomFontsDirectory": ""
}
```

- En **IIS Windows Server** funciona sin configurar nada adicional (`MigraDoc` + `Scriban` corren 100% en memoria dentro de `w3wp.exe`).
- Si en el futuro despliegas un sidecar **Gotenberg 8** para exportación **PDF/A-2b**, solo configura `Reporting:GotenbergBaseUrl` (por ejemplo `http://gotenberg:3000`).

---

## 4. Ejecutar las Pruebas y el Benchmark Local

```powershell
cd "D:\01 Proyectos\01. Web\sir-shared-monorepo\Backend"
dotnet build SIR.slnx -c Release
dotnet test SIR.slnx -c Release --no-build --logger "console;verbosity=detailed"
```
