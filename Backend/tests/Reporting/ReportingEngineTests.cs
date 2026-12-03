using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PdfSharp.Pdf.IO;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Schema;
using Xunit.Abstractions;

namespace SIR.Reporting.Tests;

public sealed class ReportingEngineTests(ITestOutputHelper output)
{
    private sealed record LiquidacionConceptoRow(
        int NumItem,
        string CodConHaber,
        decimal MtoHaber,
        string CodConDescto,
        decimal MtoDescuento);

    private sealed record ContablePagoRegularRow(
        int NumArchivo,
        string NumPoliza,
        string FecPago,
        string CodMoneda,
        string AbrvPension,
        string AbrvAfp,
        string GlsNombre,
        decimal MtoPago);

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

    [Fact]
    public async Task Archetype1_LiquidacionRv_SinglePage_WithHeaderTableTotalsAndSignature()
    {
        var generator = CreateGenerator();
        var definition = new ReportDefinition
        {
            ReportCode = "PP_RPT_LIQUIDACIONRV",
            Version = "v1",
            Title = "Liquidación de Pensión de Renta Vitalicia",
            Subtitle = "Escenario 1 - Comprobante Transaccional",
            Archetype = ReportArchetype.Voucher,
            Orientation = ReportOrientation.Portrait,
            Watermark = "DEFINITIVO",
            WatermarkLayer = ReportWatermarkLayer.Front,
            HeaderFields =
            [
                new("NUM_POLIZA", "N° Póliza", ReportFieldFormat.Code),
                new("NUM_PERPAGO", "Periodo de Pago", ReportFieldFormat.Period),
                new("GLS_NOMBEN", "Beneficiario", ReportFieldFormat.Text),
                new("GLS_AFP", "AFP Origen", ReportFieldFormat.Text),
                new("GLS_VIAPAGO", "Vía de Pago", ReportFieldFormat.Text),
                new("FEC_PAGO", "Fecha de Pago", ReportFieldFormat.Date),
            ],
            Columns =
            [
                new("NumItem", "Ítem", ReportFieldFormat.Code, ReportAlignment.Center, 0.5),
                new("CodConHaber", "Concepto Haber", ReportFieldFormat.Text, ReportAlignment.Left, 2.2),
                new("MtoHaber", "Monto Haber", ReportFieldFormat.Currency, ReportAlignment.Right, 1.2, ReportAggregate.Sum),
                new("CodConDescto", "Concepto Descuento", ReportFieldFormat.Text, ReportAlignment.Left, 2.2),
                new("MtoDescuento", "Monto Descuento", ReportFieldFormat.Currency, ReportAlignment.Right, 1.2, ReportAggregate.Sum),
            ],
            SummaryItems =
            [
                new("MTO_LIQHABER", "Total Haberes", ReportFieldFormat.Currency, false),
                new("MTO_LIQDESCUENTO", "Total Descuentos", ReportFieldFormat.Currency, false),
                new("MTO_LIQPAGAR", "Líquido a Pagar", ReportFieldFormat.Currency, true),
            ],
            Signature = new ReportSignatureDefinition(
                "Gerencia de Operaciones de Pensiones",
                "Protecta Security Compañía de Seguros",
                "PP_Firma.jpg"),
        };

        var rows = Enumerable.Range(1, 10)
            .Select(i => new LiquidacionConceptoRow(
                i,
                $"Haber pensión concepto #{i:00}",
                250.50m + i * 10m,
                i <= 3 ? $"Descuento EsSalud / Retención #{i:00}" : "-",
                i <= 3 ? 45.25m * i : 0m))
            .ToArray();

        var totalHaberes = rows.Sum(r => r.MtoHaber);
        var totalDescuentos = rows.Sum(r => r.MtoDescuento);
        var parameters = new Dictionary<string, string?>
        {
            ["NUM_POLIZA"] = "0000123456",
            ["NUM_PERPAGO"] = "202612",
            ["GLS_NOMBEN"] = "JUAN CARLOS PEREZ SALAZAR",
            ["GLS_AFP"] = "AFP INTEGRA",
            ["GLS_VIAPAGO"] = "ABONO EN CUENTA BCP",
            ["FEC_PAGO"] = "20261201",
            ["MTO_LIQHABER"] = totalHaberes.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["MTO_LIQDESCUENTO"] = totalDescuentos.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["MTO_LIQPAGAR"] = (totalHaberes - totalDescuentos).ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        var result = await generator.GenerateAsync(definition, rows, parameters, ReportOutputFormat.Pdf, ReportEngineKind.MigraDoc, "corr-liq-001");

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.Equal("application/pdf", result.Value.ContentType);
        Assert.Equal(ReportEngineKind.MigraDoc, result.Value.EngineUsed);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(result.Value.Content, 0, 5));

        using var ms = new MemoryStream(result.Value.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.Equal(1, pdf.PageCount);
        Assert.Contains("corr-liq-001", pdf.Info.Keywords);

        SaveSampleIfRequested("PP_RPT_LIQUIDACIONRV_v1.pdf", result.Value.Content);
        output.WriteLine($"[Escenario 1 - Liquidación RV] Páginas={pdf.PageCount}, Tiempo={result.Value.DurationMs} ms, Tamaño={result.Value.Content.Length:N0} bytes");
    }

    [Fact]
    public async Task Archetype2_ContableDetPagReg_1000Rows_WithGroupsTotalsPaginationAndVectorChart()
    {
        var generator = CreateGenerator();
        var definition = BuildContable1000Definition();
        var rows = BuildContableRows(1_000);
        var parameters = new Dictionary<string, string?>
        {
            ["FEC_DESDE"] = "20261101",
            ["FEC_HASTA"] = "20261130",
            ["COD_MONEDA"] = "PEN (Soles)",
            ["COD_USUARIOCREA"] = "SIR-BATCH",
        };

        var result = await generator.GenerateAsync(definition, rows, parameters, ReportOutputFormat.Pdf, ReportEngineKind.MigraDoc, "corr-cnt-1000");

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(result.Value.Content, 0, 5));

        using var ms = new MemoryStream(result.Value.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount >= 15, $"Se esperaban al menos 15 páginas para 1,000 filas + gráfico y se obtuvieron {pdf.PageCount}.");

        // También validamos la compilación HTML5/CSS + SVG con Scriban (Esquema 2)
        var htmlResult = await generator.GenerateAsync(definition, rows, parameters, ReportOutputFormat.Html, null, "corr-cnt-html");
        Assert.True(htmlResult.IsSuccess);
        var html = Encoding.UTF8.GetString(htmlResult.Value.Content);
        Assert.Contains("<svg", html);
        Assert.Contains("TOTAL GENERAL", html);

        SaveSampleIfRequested("PP_RPT_CONTABLEDETPAGREG_1000filas_v1.pdf", result.Value.Content);
        SaveSampleIfRequested("PP_RPT_CONTABLEDETPAGREG_1000filas_v1.html", htmlResult.Value.Content);
        output.WriteLine($"[Escenario 2 - 1,000 filas + Gráfico] PDF Páginas={pdf.PageCount}, PDF={result.Value.DurationMs} ms ({result.Value.Content.Length:N0} B) | HTML Scriban={htmlResult.Value.DurationMs} ms ({htmlResult.Value.Content.Length:N0} B)");
    }

    [Fact]
    public async Task Archetype3_CertificadoPension_FormalCertificate_GeneratesPdfAndHtml()
    {
        var generator = CreateGenerator();
        var definition = new ReportDefinition
        {
            ReportCode = "PP_RPT_CONCERTIFICADOPENSION",
            Version = "v1",
            Title = "Certificado de Pensión de Renta Vitalicia",
            Archetype = ReportArchetype.Certificate,
            Orientation = ReportOrientation.Portrait,
            FooterImageAsset = "Hoja-Membretada-footer-.jpg",
            HeaderFields =
            [
                new("NUM_IDENBEN", "Documento de Identidad", ReportFieldFormat.Code),
                new("TIPO_PENSION", "Tipo de Pensión", ReportFieldFormat.Text),
                new("FEC_VIGENCIA", "Fecha Vigencia", ReportFieldFormat.Date),
                new("MTO_PENSION", "Pensión Mensual", ReportFieldFormat.Currency),
            ],
            BodyParagraphs =
            [
                "Protecta Security Compañía de Seguros certifica que el(la) Sr(a). {{BENEFICIARIO}}, identificado(a) con DNI N° {{NUM_IDENBEN}}, percibe una pensión mensual vigente bajo la modalidad {{TIPO_MODALIDAD}} por el importe de S/ {{MTO_PENSION}}.",
                "Se expide el presente certificado a solicitud del interesado para los fines que estime conveniente."
            ],
            Signature = new ReportSignatureDefinition(
                "Jefatura de Administración de Pensiones",
                "Protecta Security",
                "PP_Firma.jpg"),
        };

        var parameters = new Dictionary<string, string?>
        {
            ["BENEFICIARIO"] = "MARÍA ELENA QUISPE TORRES",
            ["NUM_IDENBEN"] = "40551234",
            ["TIPO_PENSION"] = "JUBILACIÓN LEGAL",
            ["TIPO_MODALIDAD"] = "RENTA VITALICIA FAMILIAR GARANTIZADA 15 AÑOS",
            ["FEC_VIGENCIA"] = "20240501",
            ["MTO_PENSION"] = "1850.40",
        };

        var result = await generator.GenerateAsync(definition, Array.Empty<object>(), parameters, ReportOutputFormat.Pdf);
        Assert.True(result.IsSuccess);

        using var ms = new MemoryStream(result.Value.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.Equal(1, pdf.PageCount);
        SaveSampleIfRequested("PP_RPT_CONCERTIFICADOPENSION_v1.pdf", result.Value.Content);
    }

    private static void SaveSampleIfRequested(string fileName, byte[] content)
    {
        var dir = Environment.GetEnvironmentVariable("SIR_EXPORT_SAMPLES_DIR");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, fileName), content);
    }

    [Fact]
    public async Task AutoSchemaBuilder_ReplacesDynamicTtxInMemory_WithoutJsonFile()
    {
        var generator = CreateGenerator();
        var rows = BuildContableRows(25);

        var result = await generator.GenerateAutoAsync(
            "PP_RPT_AUTO_DINAMICO",
            "Listado Dinámico Generado por AutoSchema (Sin .TTX en Disco)",
            rows,
            new Dictionary<string, string?> { ["periodo"] = "2026-12" });

        Assert.True(result.IsSuccess);
        Assert.Equal("auto-v1", result.Value.TemplateVersion);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(result.Value.Content, 0, 5));
    }

    [Fact]
    public void TtxSchemaImporter_ParsesLegacyCrystalTtx_IntoDeclarativeJson()
    {
        const string sampleTtx = """
            ; Field definition file for table: ADORecordset
            NUM_ARCHIVO	number		1.00
            FEC_DESDE	string	8	string sample value
            NUM_POLIZA	string	10	string sample value
            COD_MONEDA	string	5	string sample value
            GLS_NOMBRE	string	100	string sample value
            MTO_PAGO	number		1.00
            """;

        var definition = TtxSchemaImporter.ImportFromContent("PP_RPT_CONTABLEDETPAGREG", "Detalle Contable de Pagos", sampleTtx);

        Assert.Equal("PP_RPT_CONTABLEDETPAGREG", definition.ReportCode);
        Assert.Equal(6, definition.Columns.Count);
        Assert.Equal(ReportFieldFormat.Date, definition.Columns[1].Format);
        Assert.Equal(ReportFieldFormat.Currency, definition.Columns[5].Format);
        Assert.Equal(ReportAggregate.Sum, definition.Columns[5].Aggregate);

        var roundTrip = ReportDefinition.FromJson(definition.ToJson());
        Assert.Equal(definition.Columns.Count, roundTrip.Columns.Count);
    }

    [Fact]
    public async Task Guardrails_QueuesAsyncWhenExceedingMaxSyncRows_AndEnforcesConcurrency()
    {
        var generator = CreateGenerator(new ReportingOptions { MaxSyncRows = 50, LightRowThreshold = 20, MaxConcurrentLightReports = 10, MaxConcurrentHeavyReports = 2 });
        var def = BuildContable1000Definition();
        var rows = BuildContableRows(60);

        // Cuando allowAsyncQueue = true, deriva a trabajo asíncrono sin bloquear el hilo HTTP
        var queued = await generator.GenerateAsync(def, rows, allowAsyncQueue: true);
        Assert.True(queued.IsSuccess);
        Assert.True(queued.Value.IsAsyncQueued);
        Assert.False(string.IsNullOrWhiteSpace(queued.Value.JobId));

        // Esperar brevemente a que complete en segundo plano
        ReportJobStatus? status = null;
        for (var i = 0; i < 40; i++)
        {
            status = generator.GetJobStatus(queued.Value.JobId!);
            if (status is { Status: "Completed" or "Failed" }) break;
            await Task.Delay(50);
        }

        Assert.NotNull(status);
        Assert.Equal("Completed", status!.Status);
        Assert.NotNull(status.Output);
        Assert.True(status.Output!.Content.Length > 1_000);

        // Cuando allowAsyncQueue = false, devuelve error 422 controlado
        var rejected = await generator.GenerateAsync(def, rows, allowAsyncQueue: false);
        Assert.True(rejected.IsFailure);
        Assert.Equal("E-RPT-0422", rejected.Error.Code);
    }

    [Fact]
    public async Task Benchmark_20ConcurrentRequests_SinglePageAnd1000Rows_MeasuresP50P95AndMemory()
    {
        var generator = CreateGenerator();
        var def1000 = BuildContable1000Definition();
        var rows1000 = BuildContableRows(1_000);
        var rows10 = BuildContableRows(10);

        // Warm-up para excluir JIT/carga inicial de caché de fuentes
        var warm = await generator.GenerateAsync(def1000, rows10);
        Assert.True(warm.IsSuccess);

        var memBeforeMb = GC.GetTotalMemory(forceFullCollection: true) / (1024.0 * 1024.0);
        var swSimple = Stopwatch.StartNew();
        var simpleTasks = Enumerable.Range(0, 20)
            .Select(i => generator.GenerateAsync(def1000, rows10, correlationId: $"bench-1p-{i}"))
            .ToArray();
        var simpleResults = await Task.WhenAll(simpleTasks);
        swSimple.Stop();
        Assert.All(simpleResults, r => Assert.True(r.IsSuccess));

        var simpleTimes = simpleResults.Select(r => r.Value.DurationMs).OrderBy(x => x).ToArray();

        var sw1000 = Stopwatch.StartNew();
        var heavyTasks = Enumerable.Range(0, 20)
            .Select(i => generator.GenerateAsync(def1000, rows1000, correlationId: $"bench-1k-{i}"))
            .ToArray();
        var heavyResults = await Task.WhenAll(heavyTasks);
        sw1000.Stop();
        Assert.All(heavyResults, r => Assert.True(r.IsSuccess));

        var heavyTimes = heavyResults.Select(r => r.Value.DurationMs).OrderBy(x => x).ToArray();
        var memAfterMb = GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024.0);

        output.WriteLine($"[BENCHMARK 20x Simple (10 filas)] Total={swSimple.ElapsedMilliseconds} ms | p50={simpleTimes[9]} ms | p95={simpleTimes[18]} ms | Max={simpleTimes[19]} ms");
        output.WriteLine($"[BENCHMARK 20x Masivo (1,000 filas + Gráfico)] Total={sw1000.ElapsedMilliseconds} ms | p50={heavyTimes[9]} ms | p95={heavyTimes[18]} ms | Max={heavyTimes[19]} ms | AvgSize={heavyResults.Average(r => r.Value.Content.Length):N0} B");
        output.WriteLine($"[MEMORIA GESTIONADA] Antes={memBeforeMb:0.0} MB | Después={memAfterMb:0.0} MB | Delta={memAfterMb - memBeforeMb:0.0} MB");
    }

    private static ReportDefinition BuildContable1000Definition() => new()
    {
        ReportCode = "PP_RPT_CONTABLEDETPAGREG",
        Version = "v1",
        Title = "Reporte Contable - Detalle de Pagos Regulares de Pensiones",
        Subtitle = "Escenario 2 - 1,000 Filas con Agrupación, Totales y Gráfico Vectorial",
        Archetype = ReportArchetype.Tabular,
        Orientation = ReportOrientation.Landscape,
        GroupByField = "AbrvAfp",
        GroupLabelPrefix = "AFP",
        HeaderFields =
        [
            new("FEC_DESDE", "Fecha Desde", ReportFieldFormat.Date),
            new("FEC_HASTA", "Fecha Hasta", ReportFieldFormat.Date),
            new("COD_MONEDA", "Moneda", ReportFieldFormat.Text),
            new("COD_USUARIOCREA", "Usuario Emisión", ReportFieldFormat.Code),
        ],
        Columns =
        [
            new("NumArchivo", "Archivo", ReportFieldFormat.Integer, ReportAlignment.Center, 0.7),
            new("NumPoliza", "Póliza", ReportFieldFormat.Code, ReportAlignment.Center, 1.1),
            new("FecPago", "Fecha Pago", ReportFieldFormat.Date, ReportAlignment.Center, 1.0),
            new("CodMoneda", "Mon.", ReportFieldFormat.Code, ReportAlignment.Center, 0.6),
            new("AbrvPension", "Tipo Pens.", ReportFieldFormat.Code, ReportAlignment.Center, 0.9),
            new("AbrvAfp", "AFP", ReportFieldFormat.Code, ReportAlignment.Center, 0.9),
            new("GlsNombre", "Pensionado / Beneficiario", ReportFieldFormat.Text, ReportAlignment.Left, 2.5),
            new("MtoPago", "Monto Pago", ReportFieldFormat.Currency, ReportAlignment.Right, 1.2, ReportAggregate.Sum),
        ],
        Chart = new ReportChartDefinition(
            "Distribución de Montos Pagados por AFP",
            "AbrvAfp",
            "MtoPago",
            MaxCategories: 6,
            Subtitle: "Resumen vectorial del periodo"),
    };

    private static IReadOnlyList<ContablePagoRegularRow> BuildContableRows(int count)
    {
        string[] afps = ["INTEGRA", "PRIMA", "PROFUTURO", "HABITAT"];
        string[] tipos = ["JUB", "INV", "SOB", "JUB-A"];
        return Enumerable.Range(1, count)
            .Select(i => new ContablePagoRegularRow(
                NumArchivo: 9000 + (i % 5),
                NumPoliza: $"{i:0000000000}",
                FecPago: $"202611{(i % 28) + 1:00}",
                CodMoneda: "PEN",
                AbrvPension: tipos[i % tipos.Length],
                AbrvAfp: afps[i % afps.Length],
                GlsNombre: $"PENSIONADO DEMO {i:0000} APELLIDO",
                MtoPago: 950.00m + (i % 35) * 42.75m))
            .ToArray();
    }
}
