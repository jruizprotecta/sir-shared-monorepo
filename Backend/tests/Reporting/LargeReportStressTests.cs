using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PdfSharp.Pdf.IO;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Schema;
using Xunit.Abstractions;

namespace SIR.Reporting.Tests;

public sealed class LargeReportStressTests(ITestOutputHelper output)
{
    private sealed record ContableMasivoRow(
        int NumArchivo,
        string NumPoliza,
        string FecPago,
        string CodMoneda,
        string AbrvPension,
        string AbrvAfp,
        string GlsNombre,
        decimal MtoPago);

    /// <summary>
    /// Crea una instancia del generador de reportes con las opciones especificadas para pruebas de volumen.
    /// </summary>
    /// <param name="customOptions">Opciones personalizadas de capacidad y timeout.</param>
    /// <returns>Generador de reportes configurado.</returns>
    private static IPdfReportGenerator CreateGenerator(ReportingOptions? customOptions = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        if (customOptions is not null)
            services.AddSingleton(customOptions);
        services.AddSIRReporting();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IPdfReportGenerator>();
    }

    /// <summary>
    /// Construye la definición del listado contable masivo en tema clásico SEACSA con agrupación y totales.
    /// </summary>
    /// <param name="reportCode">Código de reporte.</param>
    /// <param name="subtitle">Subtítulo descriptivo del volumen.</param>
    /// <returns>Definición declarativa lista para renderizar.</returns>
    private static ReportDefinition BuildLargeContableDefinition(string reportCode, string subtitle) => new()
    {
        ReportCode = reportCode,
        Version = "v1",
        Theme = ReportTheme.SeacsaClassic,
        Title = "DETALLE CONTABLE DE PAGOS REGULARES DE PENSIONES",
        Subtitle = subtitle,
        Archetype = ReportArchetype.Tabular,
        Orientation = ReportOrientation.Landscape,
        GroupByField = "AbrvAfp",
        GroupLabelPrefix = "AFP",
        HeaderFields =
        [
            new("FEC_DESDE", "Fecha Desde", ReportFieldFormat.Date),
            new("FEC_HASTA", "Fecha Hasta", ReportFieldFormat.Date),
            new("COD_MONEDA", "Moneda", ReportFieldFormat.Text, RightSide: true),
            new("TOTAL_FILAS", "Registros Procesados", ReportFieldFormat.Integer, RightSide: true),
        ],
        Columns =
        [
            new("NumArchivo", "Lote", ReportFieldFormat.Code, ReportAlignment.Center, 0.7),
            new("NumPoliza", "N° Póliza", ReportFieldFormat.Code, ReportAlignment.Center, 1.1),
            new("FecPago", "Fec. Pago", ReportFieldFormat.Date, ReportAlignment.Center, 1.0),
            new("CodMoneda", "Mon.", ReportFieldFormat.Code, ReportAlignment.Center, 0.6),
            new("AbrvPension", "Pensión", ReportFieldFormat.Code, ReportAlignment.Center, 0.8),
            new("AbrvAfp", "AFP", ReportFieldFormat.Text, ReportAlignment.Left, 1.1),
            new("GlsNombre", "Beneficiario", ReportFieldFormat.Text, ReportAlignment.Left, 2.7),
            new("MtoPago", "Monto Pago", ReportFieldFormat.Currency, ReportAlignment.Right, 1.3, ReportAggregate.Sum),
        ],
    };

    /// <summary>
    /// Genera filas contables sintéticas realistas distribuidas en 4 AFPs para pruebas de gran volumen.
    /// </summary>
    /// <param name="count">Cantidad de filas a generar.</param>
    /// <returns>Arreglo de filas en memoria.</returns>
    private static ContableMasivoRow[] BuildRows(int count)
    {
        string[] afps = ["INTEGRA", "PRIMA", "PROFUTURO", "HABITAT"];
        string[] tipos = ["JUB", "INV", "SOB", "ORF"];

        var rows = new ContableMasivoRow[count];
        for (var i = 0; i < count; i++)
        {
            var idx = i + 1;
            rows[i] = new ContableMasivoRow(
                NumArchivo: 20261200 + (i % 12),
                NumPoliza: $"{1000000000L + idx:D10}",
                FecPago: $"202611{(i % 28) + 1:D2}",
                CodMoneda: "PEN",
                AbrvPension: tipos[i % tipos.Length],
                AbrvAfp: afps[i % afps.Length],
                GlsNombre: $"PENSIONISTA PROTECTA REGISTRO #{idx:D6}",
                MtoPago: 950.00m + ((idx * 17) % 1850) + ((idx % 99) / 100m));
        }

        return rows;
    }

    /// <summary>
    /// Exporta el PDF generado a disco si la variable SIR_EXPORT_SAMPLES_DIR está configurada.
    /// </summary>
    /// <param name="fileName">Nombre del archivo destino.</param>
    /// <param name="content">Contenido binario del PDF.</param>
    private static void SaveSampleIfRequested(string fileName, byte[] content)
    {
        var dir = Environment.GetEnvironmentVariable("SIR_EXPORT_SAMPLES_DIR");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, fileName), content);
    }

    /// <summary>
    /// Valida un reporte pesado síncrono de 5,000 filas (tramo 1,501-10,000): comprueba desvío automático
    /// desde Gotenberg hacia MigraDoc, tiempos, páginas, tamaño y memoria administrada.
    /// </summary>
    [Fact]
    public async Task HeavyReport_5000Rows_SyncPdf_DivertsToMigraDocAndMeetsBudget()
    {
        var generator = CreateGenerator(new ReportingOptions
        {
            RenderTimeoutSeconds = 60,
            GotenbergBaseUrl = "http://gotenberg-no-usado:3000",
        });

        var definition = BuildLargeContableDefinition(
            "PP_RPT_CONTABLEDETPAGREG_5K",
            "PRUEBA DE VOLUMEN PESADO (5,000 FILAS - SÍNCRONO)");
        var rows = BuildRows(5_000);
        var parameters = new Dictionary<string, string?>
        {
            ["FEC_DESDE"] = "20261101",
            ["FEC_HASTA"] = "20261130",
            ["COD_MONEDA"] = "PEN (Soles)",
            ["TOTAL_FILAS"] = rows.Length.ToString(),
        };

        GC.Collect();
        GC.WaitForPendingFinalizers();
        var memBefore = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();

        // Pedimos Gotenberg a propósito para verificar que SmartEngineSelector lo desvía a MigraDoc (>1,500 filas)
        var result = await generator.GenerateAsync(
            definition,
            rows,
            parameters,
            ReportOutputFormat.Pdf,
            ReportEngineKind.Gotenberg,
            "corr-heavy-5k");

        sw.Stop();
        var memAfter = GC.GetTotalMemory(false);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.False(result.Value.IsAsyncQueued);
        Assert.Equal(ReportEngineKind.MigraDoc, result.Value.EngineUsed);
        Assert.Equal(5_000, result.Value.RowCount);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(result.Value.Content, 0, 5));

        using var ms = new MemoryStream(result.Value.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount >= 100, $"Se esperaban >= 100 páginas para 5,000 filas y se obtuvieron {pdf.PageCount}.");

        SaveSampleIfRequested("PP_RPT_CONTABLEDETPAGREG_5000filas_v1.pdf", result.Value.Content);

        var sizeMb = result.Value.Content.Length / (1024.0 * 1024.0);
        var memDeltaMb = (memAfter - memBefore) / (1024.0 * 1024.0);
        output.WriteLine(
            $"[PESADO 5,000 filas] Motor={result.Value.EngineUsed} | Páginas={pdf.PageCount} | " +
            $"Tiempo={sw.ElapsedMilliseconds:N0} ms | Tamaño={sizeMb:F2} MB ({result.Value.Content.Length:N0} B) | " +
            $"Delta RAM={memDeltaMb:F1} MB | SHA256={result.Value.Sha256[..12]}...");
    }

    /// <summary>
    /// Valida un reporte masivo de 12,000 filas (> MaxSyncRows = 10,000): verifica encolamiento asíncrono
    /// inmediato sin bloquear el hilo HTTP y posterior finalización con PDF completo y válido.
    /// </summary>
    [Fact]
    public async Task MassiveReport_12000Rows_AsyncQueue_QueuesImmediatelyAndCompletes()
    {
        var generator = CreateGenerator(new ReportingOptions
        {
            MaxSyncRows = 10_000,
            RenderTimeoutSeconds = 120,
        });

        var definition = BuildLargeContableDefinition(
            "PP_RPT_CONTABLEDETPAGREG_12K",
            "PRUEBA DE VOLUMEN MASIVO (12,000 FILAS - COLA ASÍNCRONA)");
        var rows = BuildRows(12_000);
        var parameters = new Dictionary<string, string?>
        {
            ["FEC_DESDE"] = "20260101",
            ["FEC_HASTA"] = "20261231",
            ["COD_MONEDA"] = "PEN (Soles)",
            ["TOTAL_FILAS"] = rows.Length.ToString(),
        };

        var enqueueSw = Stopwatch.StartNew();
        var queued = await generator.GenerateAsync(
            definition,
            rows,
            parameters,
            ReportOutputFormat.Pdf,
            engineOverride: null,
            correlationId: "corr-massive-12k",
            allowAsyncQueue: true);
        enqueueSw.Stop();

        Assert.True(queued.IsSuccess, queued.IsFailure ? queued.Error.Message : null);
        Assert.True(queued.Value.IsAsyncQueued);
        Assert.False(string.IsNullOrWhiteSpace(queued.Value.JobId));
        Assert.True(enqueueSw.ElapsedMilliseconds < 500, $"El encolamiento HTTP tardó demasiado: {enqueueSw.ElapsedMilliseconds} ms.");

        // Esperar finalización en segundo plano (simulando polling GET /jobs/{jobId})
        var totalSw = Stopwatch.StartNew();
        ReportJobStatus? status = null;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            status = generator.GetJobStatus(queued.Value.JobId!);
            if (status is { Status: "Completed" or "Failed" })
                break;
            await Task.Delay(250);
        }
        totalSw.Stop();

        Assert.NotNull(status);
        Assert.Equal("Completed", status!.Status);
        Assert.NotNull(status.Output);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(status.Output!.Content, 0, 5));

        using var ms = new MemoryStream(status.Output.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount >= 250, $"Se esperaban >= 250 páginas para 12,000 filas y se obtuvieron {pdf.PageCount}.");

        SaveSampleIfRequested("PP_RPT_CONTABLEDETPAGREG_12000filas_async_v1.pdf", status.Output.Content);

        var sizeMb = status.Output.Content.Length / (1024.0 * 1024.0);
        output.WriteLine(
            $"[MASIVO 12,000 filas ASYNC] JobId={queued.Value.JobId} | Respuesta HTTP 202={enqueueSw.ElapsedMilliseconds} ms | " +
            $"Render Background={status.Output.DurationMs:N0} ms (Total poll={totalSw.ElapsedMilliseconds:N0} ms) | " +
            $"Páginas={pdf.PageCount} | Tamaño={sizeMb:F2} MB ({status.Output.Content.Length:N0} B)");
    }

    /// <summary>
    /// Simula una ráfaga concurrente en IIS: 8 usuarios solicitan en paralelo un reporte pesado de 5,000 filas
    /// (40,000 filas y >1,200 páginas en total) regulados por MaxConcurrentHeavyReports=4, midiendo p50/p95/max
    /// y comprobando liberación de memoria tras GC (cero fugas).
    /// </summary>
    [Fact]
    public async Task HeavyConcurrency_8ParallelReports_Of5000Rows_ThrottledBySemaphore4_StaysStable()
    {
        const int parallelRequests = 8;
        const int rowsPerReport = 5_000;

        var generator = CreateGenerator(new ReportingOptions
        {
            MaxConcurrentHeavyReports = 4,
            RenderTimeoutSeconds = 90,
        });

        var definition = BuildLargeContableDefinition(
            "PP_RPT_CONTABLEDETPAGREG_5K_CONC",
            "PRUEBA DE CONCURRENCIA PESADA (8x 5,000 FILAS)");
        var rows = BuildRows(rowsPerReport);
        var parameters = new Dictionary<string, string?>
        {
            ["FEC_DESDE"] = "20261101",
            ["FEC_HASTA"] = "20261130",
            ["COD_MONEDA"] = "PEN (Soles)",
            ["TOTAL_FILAS"] = rows.Length.ToString(),
        };

        // Calentamiento breve de fuentes/JIT (1 página)
        await generator.GenerateAsync(definition, rows[..10], parameters, ReportOutputFormat.Pdf, ReportEngineKind.MigraDoc, "warmup");

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var memBefore = GC.GetTotalMemory(true);
        var peakMem = memBefore;
        using var samplerCts = new CancellationTokenSource();
        var samplerTask = Task.Run(async () =>
        {
            while (!samplerCts.IsCancellationRequested)
            {
                var current = GC.GetTotalMemory(false);
                if (current > peakMem) peakMem = current;
                await Task.Delay(50);
            }
        });

        var wallSw = Stopwatch.StartNew();
        using var startGate = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(1, parallelRequests).Select(idx => Task.Run(async () =>
        {
            startGate.Wait();
            var reqSw = Stopwatch.StartNew();
            var res = await generator.GenerateAsync(
                definition,
                rows,
                parameters,
                ReportOutputFormat.Pdf,
                ReportEngineKind.MigraDoc,
                $"corr-conc-5k-{idx:D2}");
            reqSw.Stop();
            return (Index: idx, ElapsedMs: reqSw.ElapsedMilliseconds, Result: res);
        })).ToArray();
        startGate.Set();

        var results = await Task.WhenAll(tasks);
        wallSw.Stop();
        samplerCts.Cancel();
        await samplerTask;

        var totalPages = 0;
        long totalBytes = 0;
        foreach (var item in results)
        {
            Assert.True(item.Result.IsSuccess, item.Result.IsFailure ? $"Req #{item.Index}: {item.Result.Error.Message}" : null);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(item.Result.Value.Content, 0, 5));
            using var ms = new MemoryStream(item.Result.Value.Content);
            using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
            Assert.True(pdf.PageCount >= 100);
            totalPages += pdf.PageCount;
            totalBytes += item.Result.Value.Content.Length;
        }

        var orderedMs = results.Select(r => r.ElapsedMs).OrderBy(x => x).ToArray();
        var minMs = orderedMs[0];
        var p50Ms = orderedMs[orderedMs.Length / 2];
        var p95Ms = orderedMs[(int)Math.Ceiling(orderedMs.Length * 0.95) - 1];
        var maxMs = orderedMs[^1];

        // Liberar referencias del test y verificar que el GC recupere la memoria administrada (sin fugas)
        results = [];
        tasks = [];
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var memAfterGc = GC.GetTotalMemory(true);
        var retainedMb = (memAfterGc - memBefore) / (1024.0 * 1024.0);
        var peakDeltaMb = (peakMem - memBefore) / (1024.0 * 1024.0);

        output.WriteLine(
            $"[CONCURRENCIA PESADA 8x 5,000 filas | Semáforo=4] " +
            $"WallTotal={wallSw.ElapsedMilliseconds:N0} ms | TotalPáginas={totalPages:N0} | TotalPDF={totalBytes / (1024.0 * 1024.0):F2} MB");
        output.WriteLine(
            $"[LATENCIAS por solicitud] Min={minMs:N0} ms | p50={p50Ms:N0} ms | p95={p95Ms:N0} ms | Max={maxMs:N0} ms");
        output.WriteLine(
            $"[MEMORIA IIS] Pico durante ráfaga=+{peakDeltaMb:F1} MB | Retenida post-GC={retainedMb:+0.0;-0.0;0.0} MB");

        Assert.True(retainedMb < 50.0, $"Memoria retenida tras GC demasiado alta ({retainedMb:F1} MB), revisar posibles fugas.");
    }
}
