using SIR.Reporting.Schema;
using SIR.SharedKernel.Results;

namespace SIR.Reporting.Abstractions;

/// <summary>
/// Motores de renderizado soportados por SIR.Reporting (ambos 100% Open Source a costo $0).
/// </summary>
public enum ReportEngineKind
{
    /// <summary>
    /// Esquema 1: Motor C# nativo en proceso con PDFsharp / MigraDoc v6 (MIT). Ideal para IIS Windows y Linux.
    /// </summary>
    MigraDoc,

    /// <summary>
    /// Esquema 2: Compilación HTML5/CSS con Scriban (BSD-2) + conversión PDF/A vía Gotenberg 8 (MIT).
    /// </summary>
    Gotenberg,

    /// <summary>
    /// Vista previa HTML5/CSS + SVG instantánea generada en proceso con Scriban (sin costo de conversión PDF).
    /// </summary>
    HtmlPreview,
}

/// <summary>
/// Formato de salida solicitado para el reporte.
/// </summary>
public enum ReportOutputFormat
{
    /// <summary>
    /// Documento binario PDF (application/pdf).
    /// </summary>
    Pdf,

    /// <summary>
    /// Vista previa imprimible HTML5 con CSS @page y gráficos SVG (text/html).
    /// </summary>
    Html,
}

public sealed class ReportingOptions
{
    public const string SectionName = "Reporting";

    public ReportEngineKind DefaultEngine { get; set; } = ReportEngineKind.MigraDoc;

    public int LightRowThreshold { get; set; } = 1_500;

    public int MaxSyncRows { get; set; } = 10_000;

    public int MaxConcurrentLightReports { get; set; } = 20;

    public int MaxConcurrentHeavyReports { get; set; } = 4;

    public int RenderTimeoutSeconds { get; set; } = 30;

    public string? GotenbergBaseUrl { get; set; }

    public bool FallbackToMigraDocWhenGotenbergUnavailable { get; set; } = true;

    public string? GotenbergPdfAFormat { get; set; }

    public string? CustomFontsDirectory { get; set; }

    public int AsyncJobRetentionMinutes { get; set; } = 60;
}

public sealed record ReportOutput(
    byte[] Content,
    string ContentType,
    string FileName,
    string ReportCode,
    string TemplateVersion,
    ReportEngineKind EngineUsed,
    int RowCount,
    long DurationMs,
    string Sha256,
    bool IsAsyncQueued = false,
    string? JobId = null);

public sealed record ReportJobStatus(
    string JobId,
    string ReportCode,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    ReportOutput? Output,
    Error? Error);

public interface IPdfReportGenerator
{
    /// <summary>
    /// Genera un reporte a partir de una definición declarativa y una colección tipada de filas en memoria.
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO o entidad del microservicio propietario.</typeparam>
    /// <param name="definition">Definición declarativa del reporte (.report.json).</param>
    /// <param name="items">Colección en memoria obtenida tras liberar la conexión de base de datos.</param>
    /// <param name="parameters">Parámetros y metadatos de cabecera del reporte.</param>
    /// <param name="format">Formato de salida deseado (PDF o HTML).</param>
    /// <param name="engineOverride">Motor solicitado explícitamente; nulo usa la selección inteligente.</param>
    /// <param name="correlationId">Identificador de correlación HTTP para trazabilidad en logs y PDF.</param>
    /// <param name="allowAsyncQueue">Indica si reportes superiores al límite síncrono se encolan en segundo plano.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <param name="additionalDatasets">Conjuntos de filas opcionales para tablas adicionales (multi-tabla) identificados por su clave.</param>
    /// <returns>Resultado con el documento generado, acuse de cola asíncrona o error controlado.</returns>
    Task<Result<ReportOutput>> GenerateAsync<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters = null,
        ReportOutputFormat format = ReportOutputFormat.Pdf,
        ReportEngineKind? engineOverride = null,
        string? correlationId = null,
        bool allowAsyncQueue = true,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, IEnumerable<object>>? additionalDatasets = null);

    /// <summary>
    /// Genera un reporte infiriendo automáticamente su esquema en memoria desde las propiedades del DTO
    /// (reemplazo directo de la generación dinámica de archivos .ttx en disco).
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO o registro del cursor.</typeparam>
    /// <param name="reportCode">Código del reporte (por ejemplo PP_RPT_CONTABLEDETPAGREG).</param>
    /// <param name="title">Título visible del documento.</param>
    /// <param name="items">Filas en memoria.</param>
    /// <param name="parameters">Filtros o metadatos de cabecera.</param>
    /// <param name="format">Formato de salida (PDF o HTML).</param>
    /// <param name="engineOverride">Motor solicitado opcionalmente.</param>
    /// <param name="correlationId">Identificador de correlación.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado con el documento generado o error controlado.</returns>
    Task<Result<ReportOutput>> GenerateAutoAsync<TItem>(
        string reportCode,
        string title,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters = null,
        ReportOutputFormat format = ReportOutputFormat.Pdf,
        ReportEngineKind? engineOverride = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consulta el estado de un trabajo asíncrono encolado cuando el volumen supera el límite síncrono.
    /// </summary>
    /// <param name="jobId">Identificador del trabajo devuelto por el guardrail asíncrono.</param>
    /// <returns>Estado del trabajo o nulo si expiró o no existe.</returns>
    ReportJobStatus? GetJobStatus(string jobId);
}

public interface IPdfEngineAdapter
{
    ReportEngineKind EngineKind { get; }

    /// <summary>
    /// Renderiza un modelo de reporte ya calculado hacia el contenido binario final.
    /// </summary>
    /// <param name="model">Modelo completo con filas formateadas, grupos, totales y series de gráfico.</param>
    /// <param name="correlationId">Correlación de la solicitud para incrustar en metadatos.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Bytes del documento generado y tipo MIME.</returns>
    Task<(byte[] Content, string ContentType)> RenderAsync(
        ComputedReportModel model,
        string correlationId,
        CancellationToken cancellationToken);
}

public interface ICustomReportTemplate
{
    string ReportCode { get; }

    /// <summary>
    /// Permite a un microservicio registrar un renderizador completamente a medida para un reporte con
    /// diagramación excepcional, conservando los guardrails, métricas y trazabilidad de SIR.Reporting.
    /// </summary>
    /// <param name="model">Modelo calculado del reporte.</param>
    /// <param name="format">Formato solicitado (PDF o HTML).</param>
    /// <param name="correlationId">Identificador de correlación HTTP.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Contenido binario y tipo MIME generado por la plantilla personalizada.</returns>
    Task<(byte[] Content, string ContentType)> RenderCustomAsync(
        ComputedReportModel model,
        ReportOutputFormat format,
        string correlationId,
        CancellationToken cancellationToken);
}
