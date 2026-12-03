using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Engines.Gotenberg;
using SIR.Reporting.Engines.MigraDoc;
using SIR.Reporting.Schema;
using SIR.SharedKernel.Results;

namespace SIR.Reporting.Guardrails;

public sealed class ReportingMetrics : IDisposable
{
    public const string MeterName = "SIR.Reporting";

    private readonly Meter meter = new(MeterName, "1.0.0");
    private readonly Histogram<double> durationMs;
    private readonly Histogram<long> sizeBytes;
    private readonly Counter<long> errors;

    /// <summary>
    /// Inicializa los instrumentos OpenTelemetry de reportería PDF.
    /// </summary>
    public ReportingMetrics()
    {
        durationMs = meter.CreateHistogram<double>("sir.reporting.duration_ms", "ms", "Duración de generación de reportes.");
        sizeBytes = meter.CreateHistogram<long>("sir.reporting.size_bytes", "By", "Tamaño del documento generado.");
        errors = meter.CreateCounter<long>("sir.reporting.errors", "{error}", "Errores controlados o técnicos al generar reportes.");
    }

    /// <summary>
    /// Registra una generación exitosa con sus etiquetas de diagnóstico.
    /// </summary>
    /// <param name="reportCode">Código del reporte.</param>
    /// <param name="engine">Motor utilizado.</param>
    /// <param name="rowCount">Cantidad de filas procesadas.</param>
    /// <param name="elapsedMs">Tiempo total en milisegundos.</param>
    /// <param name="bytes">Tamaño en bytes del documento.</param>
    public void RecordSuccess(string reportCode, ReportEngineKind engine, int rowCount, double elapsedMs, long bytes)
    {
        var tags = new TagList
        {
            { "report_code", reportCode },
            { "engine", engine.ToString().ToLowerInvariant() },
            { "row_bucket", rowCount <= 1_500 ? "light" : rowCount <= 10_000 ? "heavy" : "batch" },
        };
        durationMs.Record(elapsedMs, tags);
        sizeBytes.Record(bytes, tags);
    }

    /// <summary>
    /// Incrementa el contador de fallos de generación.
    /// </summary>
    /// <param name="reportCode">Código del reporte.</param>
    /// <param name="reason">Clasificación del fallo.</param>
    public void RecordError(string reportCode, string reason)
    {
        errors.Add(1, new TagList
        {
            { "report_code", reportCode },
            { "reason", reason },
        });
    }

    /// <summary>
    /// Libera los recursos del medidor de métricas.
    /// </summary>
    public void Dispose() => meter.Dispose();
}

public sealed class BoundedConcurrencyGuard : IDisposable
{
    private readonly SemaphoreSlim lightSemaphore;
    private readonly SemaphoreSlim heavySemaphore;
    private readonly int lightThreshold;

    /// <summary>
    /// Inicializa los semáforos independientes para reportes ligeros (hasta 1,500 filas) y pesados (hasta 10,000 filas).
    /// </summary>
    /// <param name="options">Opciones de capacidad de reportería.</param>
    public BoundedConcurrencyGuard(ReportingOptions options)
    {
        lightThreshold = Math.Max(1, options.LightRowThreshold);
        lightSemaphore = new SemaphoreSlim(Math.Max(1, options.MaxConcurrentLightReports));
        heavySemaphore = new SemaphoreSlim(Math.Max(1, options.MaxConcurrentHeavyReports));
    }

    /// <summary>
    /// Adquiere un cupo de concurrencia acorde al volumen de filas para evitar saturación de CPU/RAM en IIS.
    /// </summary>
    /// <param name="rowCount">Cantidad de filas del reporte.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Manejador desechable que libera el cupo al concluir el renderizado.</returns>
    public async Task<IDisposable> AcquireAsync(int rowCount, CancellationToken cancellationToken)
    {
        var target = rowCount <= lightThreshold ? lightSemaphore : heavySemaphore;
        await target.WaitAsync(cancellationToken);
        return new Releaser(target);
    }

    /// <summary>
    /// Libera los semáforos internos.
    /// </summary>
    public void Dispose()
    {
        lightSemaphore.Dispose();
        heavySemaphore.Dispose();
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;

        /// <summary>
        /// Libera una sola vez el semáforo adquirido.
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
                semaphore.Release();
        }
    }
}

public sealed class PdfReportGenerator(
    MigraDocEngineAdapter migraDocAdapter,
    ScribanHtmlCompiler htmlCompiler,
    GotenbergEngineAdapter gotenbergAdapter,
    BoundedConcurrencyGuard concurrencyGuard,
    ReportingMetrics metrics,
    ReportingOptions options,
    IEnumerable<ICustomReportTemplate> customTemplates,
    ILogger<PdfReportGenerator> logger) : IPdfReportGenerator
{
    private readonly ConcurrentDictionary<string, ReportJobStatus> jobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ICustomReportTemplate> customTemplateMap =
        customTemplates.ToDictionary(t => t.ReportCode, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Ejecuta el pipeline completo de generación de reportes en memoria: valida umbrales anti-saturación,
    /// calcula agrupaciones/totales/gráficos, selecciona el motor óptimo y mide observabilidad.
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO del microservicio propietario.</typeparam>
    /// <param name="definition">Definición declarativa del reporte.</param>
    /// <param name="items">Filas ya extraídas en memoria tras liberar la conexión de base de datos.</param>
    /// <param name="parameters">Parámetros de cabecera.</param>
    /// <param name="format">Formato PDF o HTML.</param>
    /// <param name="engineOverride">Motor solicitado opcionalmente.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="allowAsyncQueue">Indica si se deriva a cola en segundo plano cuando excede MaxSyncRows.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <param name="additionalDatasets">Conjuntos de filas opcionales para tablas adicionales (multi-tabla).</param>
    /// <returns>Documento generado, acuse de cola asíncrona o error controlado.</returns>
    public async Task<Result<ReportOutput>> GenerateAsync<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters = null,
        ReportOutputFormat format = ReportOutputFormat.Pdf,
        ReportEngineKind? engineOverride = null,
        string? correlationId = null,
        bool allowAsyncQueue = true,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, IEnumerable<object>>? additionalDatasets = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(items);

        var corr = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("D") : correlationId;

        if (items.Count > options.MaxSyncRows)
        {
            if (!allowAsyncQueue)
            {
                metrics.RecordError(definition.ReportCode, "max_sync_rows_exceeded");
                return Error.BusinessRule(
                    "E-RPT-0422",
                    $"El reporte supera el límite síncrono de {options.MaxSyncRows:N0} filas (~250 páginas) y debe ejecutarse de forma asíncrona.");
            }

            var jobId = EnqueueBackgroundJob(definition, items, parameters, format, corr, additionalDatasets);
            return Result.Success(new ReportOutput(
                Content: [],
                ContentType: "application/json",
                FileName: BuildFileName(definition, format),
                ReportCode: definition.ReportCode,
                TemplateVersion: definition.Version,
                EngineUsed: ReportEngineKind.MigraDoc,
                RowCount: items.Count,
                DurationMs: 0,
                Sha256: string.Empty,
                IsAsyncQueued: true,
                JobId: jobId));
        }

        return await ExecuteRenderCoreAsync(definition, items, parameters, format, engineOverride, corr, additionalDatasets, cancellationToken);
    }

    /// <summary>
    /// Genera un reporte infiriendo el esquema directamente desde las propiedades del DTO en memoria
    /// (reemplazo sin disco de los archivos .ttx legados).
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO.</typeparam>
    /// <param name="reportCode">Código del reporte.</param>
    /// <param name="title">Título visible.</param>
    /// <param name="items">Filas en memoria.</param>
    /// <param name="parameters">Parámetros de cabecera.</param>
    /// <param name="format">Formato PDF o HTML.</param>
    /// <param name="engineOverride">Motor solicitado opcionalmente.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado con el documento generado.</returns>
    public Task<Result<ReportOutput>> GenerateAutoAsync<TItem>(
        string reportCode,
        string title,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters = null,
        ReportOutputFormat format = ReportOutputFormat.Pdf,
        ReportEngineKind? engineOverride = null,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        var definition = AutoSchemaBuilder.BuildFromType<TItem>(reportCode, title);
        return GenerateAsync(definition, items, parameters, format, engineOverride, correlationId, true, cancellationToken);
    }

    /// <summary>
    /// Consulta el estado de un trabajo asíncrono encolado para reportes superiores a MaxSyncRows.
    /// </summary>
    /// <param name="jobId">Identificador del trabajo.</param>
    /// <returns>Estado actual o nulo si no existe.</returns>
    public ReportJobStatus? GetJobStatus(string jobId) =>
        jobs.TryGetValue(jobId, out var status) ? status : null;

    /// <summary>
    /// Ejecuta el cálculo en memoria y la renderización protegida por semáforo y timeout estricto.
    /// </summary>
    /// <typeparam name="TItem">Tipo de fila.</typeparam>
    /// <param name="definition">Definición declarativa.</param>
    /// <param name="items">Filas en memoria.</param>
    /// <param name="parameters">Parámetros de cabecera.</param>
    /// <param name="format">Formato de salida.</param>
    /// <param name="engineOverride">Motor solicitado.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="additionalDatasets">Conjuntos de filas opcionales para tablas adicionales.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Resultado con bytes, duración y hash SHA-256.</returns>
    private async Task<Result<ReportOutput>> ExecuteRenderCoreAsync<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters,
        ReportOutputFormat format,
        ReportEngineKind? engineOverride,
        string correlationId,
        IReadOnlyDictionary<string, IEnumerable<object>>? additionalDatasets,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, options.RenderTimeoutSeconds)));

        var selectedEngine = SelectEngine(format, engineOverride, items.Count);

        try
        {
            using var slot = await concurrencyGuard.AcquireAsync(items.Count, timeoutCts.Token);
            var model = ReportSummaryCalculator.Compute(definition, items, parameters, DateTimeOffset.UtcNow, additionalDatasets);

            (byte[] content, string contentType) rendered;
            var actualEngine = selectedEngine;

            if (customTemplateMap.TryGetValue(definition.ReportCode, out var customTemplate))
            {
                rendered = await customTemplate.RenderCustomAsync(model, format, correlationId, timeoutCts.Token);
            }
            else if (selectedEngine == ReportEngineKind.HtmlPreview)
            {
                rendered = await htmlCompiler.RenderAsync(model, correlationId, timeoutCts.Token);
            }
            else if (selectedEngine == ReportEngineKind.Gotenberg)
            {
                if (!string.IsNullOrWhiteSpace(options.GotenbergBaseUrl))
                {
                    rendered = await gotenbergAdapter.RenderAsync(model, correlationId, timeoutCts.Token);
                }
                else if (options.FallbackToMigraDocWhenGotenbergUnavailable)
                {
                    logger.LogInformation(
                        "GotenbergBaseUrl no está configurado para {ReportCode}; usando Esquema 1 (MigraDoc) como fallback. Corr={CorrelationId}",
                        definition.ReportCode, correlationId);
                    actualEngine = ReportEngineKind.MigraDoc;
                    rendered = await migraDocAdapter.RenderAsync(model, correlationId, timeoutCts.Token);
                }
                else
                {
                    metrics.RecordError(definition.ReportCode, "gotenberg_not_configured");
                    return Error.Failure("E-RPT-0503", "El motor Gotenberg no está configurado en este ambiente.");
                }
            }
            else
            {
                rendered = await migraDocAdapter.RenderAsync(model, correlationId, timeoutCts.Token);
            }

            sw.Stop();
            var hash = Convert.ToHexStringLower(SHA256.HashData(rendered.content));
            metrics.RecordSuccess(definition.ReportCode, actualEngine, items.Count, sw.Elapsed.TotalMilliseconds, rendered.content.Length);

            return Result.Success(new ReportOutput(
                Content: rendered.content,
                ContentType: rendered.contentType,
                FileName: BuildFileName(definition, format),
                ReportCode: definition.ReportCode,
                TemplateVersion: definition.Version,
                EngineUsed: actualEngine,
                RowCount: items.Count,
                DurationMs: sw.ElapsedMilliseconds,
                Sha256: hash));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            metrics.RecordError(definition.ReportCode, "timeout");
            return Error.Failure(ErrorCodes.DependencyTimeout, "La generación del reporte excedió el tiempo máximo permitido.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al generar el reporte {ReportCode}. Corr={CorrelationId}", definition.ReportCode, correlationId);
            metrics.RecordError(definition.ReportCode, ex.GetType().Name);
            return Error.Failure(ErrorCodes.InternalError);
        }
    }

    /// <summary>
    /// Implementa el SmartEngineSelector: protege a Chromium/Gotenberg derivando listados masivos (> LightRowThreshold)
    /// hacia el motor C# en proceso (PDFsharp/MigraDoc v6).
    /// </summary>
    /// <param name="format">Formato de salida.</param>
    /// <param name="engineOverride">Motor solicitado explícitamente.</param>
    /// <param name="rowCount">Cantidad de filas.</param>
    /// <returns>Motor óptimo seleccionado.</returns>
    private ReportEngineKind SelectEngine(ReportOutputFormat format, ReportEngineKind? engineOverride, int rowCount)
    {
        if (format == ReportOutputFormat.Html) return ReportEngineKind.HtmlPreview;

        var requested = engineOverride ?? options.DefaultEngine;
        if (requested == ReportEngineKind.Gotenberg && rowCount > options.LightRowThreshold)
            return ReportEngineKind.MigraDoc;

        return requested == ReportEngineKind.HtmlPreview ? ReportEngineKind.MigraDoc : requested;
    }

    /// <summary>
    /// Encola la generación de un reporte masivo (> MaxSyncRows) en segundo plano sin bloquear el hilo HTTP de IIS.
    /// </summary>
    /// <typeparam name="TItem">Tipo de fila.</typeparam>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="items">Instantánea de filas en memoria.</param>
    /// <param name="parameters">Parámetros.</param>
    /// <param name="format">Formato de salida.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="additionalDatasets">Conjuntos de filas opcionales para tablas adicionales.</param>
    /// <returns>Identificador del trabajo encolado.</returns>
    private string EnqueueBackgroundJob<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters,
        ReportOutputFormat format,
        string correlationId,
        IReadOnlyDictionary<string, IEnumerable<object>>? additionalDatasets)
    {
        PruneExpiredJobs();
        var jobId = $"rpt-{Guid.NewGuid():N}";
        var created = DateTimeOffset.UtcNow;
        var snapshot = items.ToArray();
        var additionalSnapshot = additionalDatasets?.ToDictionary(
            kv => kv.Key,
            kv => (IEnumerable<object>)kv.Value.ToArray(),
            StringComparer.OrdinalIgnoreCase);
        jobs[jobId] = new ReportJobStatus(jobId, definition.ReportCode, "Queued", created, null, null, null);

        _ = Task.Run(async () =>
        {
            jobs[jobId] = new ReportJobStatus(jobId, definition.ReportCode, "Processing", created, null, null, null);
            var result = await ExecuteRenderCoreAsync(
                definition, snapshot, parameters, format, ReportEngineKind.MigraDoc, correlationId, additionalSnapshot, CancellationToken.None);

            jobs[jobId] = result.IsSuccess
                ? new ReportJobStatus(jobId, definition.ReportCode, "Completed", created, DateTimeOffset.UtcNow, result.Value, null)
                : new ReportJobStatus(jobId, definition.ReportCode, "Failed", created, DateTimeOffset.UtcNow, null, result.Error);
        });

        return jobId;
    }

    /// <summary>
    /// Elimina trabajos en memoria expirados según la política TTL de retención.
    /// </summary>
    private void PruneExpiredJobs()
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-Math.Max(5, options.AsyncJobRetentionMinutes));
        foreach (var kv in jobs)
        {
            if (kv.Value.CreatedAtUtc < cutoff)
                jobs.TryRemove(kv.Key, out _);
        }
    }

    /// <summary>
    /// Genera un nombre de archivo seguro con código de reporte, versión y extensión.
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="format">Formato de salida.</param>
    /// <returns>Nombre de archivo sugerido para descarga.</returns>
    private static string BuildFileName(ReportDefinition definition, ReportOutputFormat format)
    {
        var ext = format == ReportOutputFormat.Html ? "html" : "pdf";
        var safeCode = string.Concat(definition.ReportCode.Where(c => char.IsLetterOrDigit(c) || c is '_' or '-'));
        return $"{safeCode}_{definition.Version}.{ext}";
    }
}
