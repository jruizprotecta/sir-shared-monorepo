# ADR-001: Motor Transversal de Generación de Reportes PDF y HTML (`SIR.Reporting`) en .NET 10

- **Estado:** Aprobado e Implementado en SIR (`Backend/shared/Reporting/SIR.Reporting.csproj`)
- **Fecha:** 2026-12-01
- **Contexto:** Migración SEACSA hacia el monorepo `SIR` (.NET 10, DDD + Arquitectura Hexagonal, IIS sobre Windows Server con portabilidad a contenedores Linux)

---

## 1. Contexto y Problema

La plataforma legada (VB6 / VB.NET 2003) depende de **128 archivos binarios `.rpt` (99 activos)** de Crystal Reports y **50 archivos `.TTX`** que se generaban o actualizaban en disco cada vez que se leía un `ADORecordset`. Al migrar hacia microservicios `.NET 10` bajo DDD y Arquitectura Hexagonal en `SIR`, necesitamos una solución para generar comprobantes transaccionales, certificados formales y listados masivos (1,000 a 10,000 filas con tablas, subtotales y gráficos) cumpliendo cuatro restricciones clave:

1. **Licenciamiento $0 para empresas con facturación > $1M USD anuales:** Se requieren licencias Open Source permisivas reales (MIT / BSD-2-Clause), sin cláusulas por ingresos ni licencias copyleft virales (AGPLv3).
2. **Despliegue principal sobre IIS en Windows Server (`w3wp.exe` InProcess):** Cero escritura en disco local (`IIS_IUSRS`), cero dependencia obligatoria de Docker para generar PDFs cotidianos, y portabilidad hacia contenedores Linux (`CorporateFontResolver`).
3. **Respeto estricto a DDD + Arquitectura Hexagonal:** Los DTOs y cursores Oracle (`SIR.Data.Oracle`) nacen y pertenecen a cada microservicio de dominio (`Certificaciones`, `Pensiones`, `Polizas`, etc.).
4. **Mantenibilidad y versionamiento en Git:** Reemplazar los binarios `.rpt` y `.ttx` en disco por esquemas declarativos en texto plano UTF-8 (`.report.json`) y auto-esquema en memoria auditable vía `git diff`.

---

## 2. Alternativas Evaluadas (Matriz de Decisión)

| Alternativa | Licencia / Costo (> $1M USD) | Ventajas | Desventajas | Veredicto |
| :--- | :--- | :--- | :--- | :--- |
| **PDFsharp / MigraDoc v6.2.4** *(envuelto en `SIR.Reporting`)* | **MIT ($0 perpetuo)** | Nativo en `.NET 10` e IIS (`w3wp.exe`); compilación Core compatible con Linux; altísimo rendimiento; gráficos vectoriales `XGraphics`; nuestra capa oculta su verbosidad. | API nativa verbosa si se usa sin abstracción; PDF/A estricto básico. | **Seleccionado — Esquema 1 (Motor Principal en IIS)** |
| **Scriban 7.6.1 + Gotenberg 8** | **BSD-2 + MIT ($0 perpetuo)** | Vista previa HTML5/CSS + `<svg>` en IIS (~5–35 ms); Gotenberg aísla Chromium fuera de `.NET` y soporta **PDF/A-1a/2b/3b** nativo. | Gotenberg exige contenedor Linux aparte; mayor latencia y consumo de RAM en tablas HTML > 2,500 filas. | **Seleccionado — Esquema 2 (Vista Previa HTML + Sidecar PDF/A)** |
| **QuestPDF** | **Comercial > $1M USD** ($699–$1,999/año) | API fluida C# y alto rendimiento. | No es gratuita para nuestra facturación > $1M USD; depende de binarios nativos `SkiaSharp`/`QPDF`. | **Descartado** por costo comercial |
| **PuppeteerSharp / Playwright** | MIT / Apache 2.0 ($0) | HTML5/CSS completo. | Imagen Docker +400–600 MB; alto riesgo en IIS (`w3wp.exe`) de procesos Chromium zombies y fugas de RAM. | **Descartado** |
| **iText v8 / v9** | **AGPLv3** o Comercial alto | Líder en firma PAdES y PDF/A estricto. | AGPLv3 viral incompatible con software corporativo; costo comercial elevado. | **Descartado** |
| **FastReport / Telerik / DevExpress** | Comercial ($500–$1,500+/dev) | Diseñador WYSIWYG para no-devs. | Costo recurrente, vendor lock-in y plantillas propietarias. | **Descartado** |
| **wkhtmltopdf / DinkToPdf** | LGPL | Legado conocido. | Proyecto abandonado sin parches de seguridad sobre QtWebKit obsoleto. | **Descartado formalmente** |

---

## 3. Decisiones de Arquitectura

### 3.1. Librería Transversal (`shared/Reporting/SIR.Reporting.csproj`) en lugar de Microservicio Central de Negocio
- `SIR.Reporting` se ubica en `/BuildingBlocks/` junto a `SIR.Data.Oracle`, `SIR.SharedKernel`, `SIR.ServiceDefaults`, `SIR.Api.Common` y `SIR.Application.Common`.
- **Solo la capa `Infrastructure`** (`Infrastructure/Adapters/Reporting/`) de cada microservicio referencia `SIR.Reporting`. Las capas `Domain` y `Application` permanecen 100% libres de dependencias de PDF/HTML y trabajan únicamente con puertos propios (por ejemplo `IStudyCertificatesReportRenderer`) y `Result<T>`.
- Evita duplicar DTOs entre dominios y elimina el tráfico HTTP interno de serializar miles de filas hacia un servicio central.

### 3.2. Reemplazo en Memoria de los Archivos `.TTX` y Versionamiento en Git
- **Desacople Oracle ↔ PDF:** El microservicio lee el `SYS_REFCURSOR` mediante `SIR.Data.Oracle` hacia una colección en memoria (`IReadOnlyList<TDto>`) y cierra la conexión Oracle inmediatamente (0 conexiones consumidas durante el dibujo del PDF, preservando el presupuesto global de 300 conexiones).
- **Dos modos de definición sin disco:**
  1. **Declarativo versionado (`.v1.report.json`):** Archivo UTF-8 embebido/versionado en Git con soporte multi-versión (`v1`, `v2`), auditable línea por línea en Pull Requests.
  2. **Auto-esquema en memoria (`AutoSchemaBuilder`):** Reemplaza directamente la generación dinámica de `.ttx` inspeccionando las propiedades del DTO (`SourceColumnAttribute` y prefijos SEACSA `MTO_*`, `FEC_*`, `PER_*`, `NUM_*`, `COD_*`, `GLS_*`), calculando totales y eligiendo orientación `Portrait` (≤ 8 columnas) o `Landscape` (> 8 columnas).
- **Herramienta de migración (`TtxSchemaImporter`):** Parsea cualquier `.TTX` heredado de `Reportes/Estructura/` y produce su `.v1.report.json` base.

### 3.3. Política de Capacidad, Límites de Páginas y Guardrails Anti-Saturación en IIS

| Nivel Operativo | Volumen (Filas / Páginas) | Estrategia en `SIR.Reporting` |
| :--- | :--- | :--- |
| **Nivel 1: Transaccional Rápido** | **1 a 1,500 filas** *(1 a ~40 páginas)* | Descarga síncrona HTTP `200 OK` (`application/pdf` o `text/html`). Semáforo ligero (`MaxConcurrentLightReports = 20`). |
| **Nivel 2: Masivo Síncrono Protegido** | **1,501 a 10,000 filas** *(~41 a 250 páginas)* | Descarga síncrona protegida en Esquema 1 (`MigraDoc/PDFsharp`, `SmartEngineSelector` protege a Chromium). Semáforo pesado (`MaxConcurrentHeavyReports = 4`) + `CorporateAssetCache` Singleton en RAM. |
| **Nivel 3: Batch Asíncrono** | **> 10,000 filas** *(> 250 páginas)* | Guardrail activo: responde en modo asíncrono (`IsAsyncQueued = true`, `JobId` / HTTP `202 Accepted`) procesando en segundo plano con retención TTL para no bloquear hilos de `w3wp.exe`. |

### 3.4. Almacenamiento, Seguridad y Observabilidad
- **Almacenamiento:** Los reportes síncronos (Niveles 1 y 2) se transmiten desde `MemoryStream` sin tocar disco. Los reportes asíncronos/operativos se almacenan con TTL (24–72 h en Object Storage en producción; en memoria acotada en desarrollo). Los comprobantes con valor legal guardan el snapshot JSON inmutable + versión de plantilla (`v1`, `v2`) para regeneración exacta o archivo PDF/A-2b.
- **Observabilidad (`System.Diagnostics.Metrics`):** Meter `SIR.Reporting` con `sir.reporting.duration_ms`, `sir.reporting.size_bytes` y `sir.reporting.errors`; propagación de `X-Correlation-ID` hasta los metadatos internos del PDF (`Keywords`) y headers HTTP `X-Report-Engine`, `X-Report-Duration-Ms` y `X-Report-Sha256`.

---

## 4. Resultados Reales del Benchmark en .NET 10 (`SIR.Reporting.Tests`)

Ejecutado en modo `Release` sobre `.NET 10.0.13` con `PDFsharp-MigraDoc 6.2.4` (MIT) y `Scriban 7.6.1` (BSD-2), 0 advertencias y 0 vulnerabilidades en `NuGetAuditMode=all`:

| Escenario Evaluado | Páginas | Tiempo Medido | Tamaño | Observaciones |
| :--- | :---: | :---: | :---: | :--- |
| **Escenario 1 — Comprobante Liquidación RV (`PP_RPT_LIQUIDACIONRV`, 10 ítems + firma + marca de agua)** | **1 pág** | **p50: 11 ms / p95: 14 ms** *(20 reqs concurrentes)* | **106 KB** | Cumple holgadamente el SLA síncrono (< 500 ms). |
| **Escenario 2 — Contable Detalle Pagos (`PP_RPT_CONTABLEDETPAGREG`, 1,000 filas + grupos AFP + subtotales + gráfico vectorial `XGraphics`)** | **35 págs** | **p50: 246 ms / p95: 426 ms / Max: 511 ms** *(20 reqs concurrentes)* | **409 KB** | Encabezado repetido, `"Página X de Y"` y página de gráfico vectorial nítido. |
| **Escenario 2 — Vista Previa HTML5/CSS + `<svg>` (`Scriban 7.6.1`, 1,000 filas)** | N/A (HTML) | **35 ms** | **839 KB** | Renderizado instantáneo en IIS sin contenedor externo. |
| **Escenario 3 — Certificado de Pensión (`PP_RPT_CONCERTIFICADOPENSION`, membrete completo + firma)** | **1 pág** | **11 ms** | **~110 KB** | Hoja membretada superior/inferior desde `CorporateAssetCache`. |
| **Consumo de Memoria Gestionada (40 PDFs concurrentes: 20 simples + 20 masivos de 35 págs)** | 720 págs totales | — | **Delta: +49.6 MB** *(7.0 → 56.5 MB)* | Sin fugas ni presión crítica sobre `w3wp.exe` en IIS. |

---

## 5. Recomendaciones de Operación en IIS (Windows Server)

1. Configurar `<AspNetCoreHostingModel>InProcess</AspNetCoreHostingModel>` en las APIs desplegadas en IIS.
2. Excluir `application/pdf` de la compresión dinámica GZip/Brotli en IIS (PDFsharp ya comprime los flujos internos con FlateDecode).
3. Configurar `requestTimeout="00:02:00"` para permitir descargas protegidas de Nivel 2 (hasta 10,000 filas / ~250 páginas).
4. En contenedores Linux opcionales, instalar `fonts-liberation` o definir `Reporting:CustomFontsDirectory` apuntando a archivos `.ttf` corporativos.
