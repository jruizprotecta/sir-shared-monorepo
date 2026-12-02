using System.Net.Http.Headers;
using System.Text;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Engines.Gotenberg;

public sealed class GotenbergEngineAdapter(
    HttpClient httpClient,
    ScribanHtmlCompiler htmlCompiler,
    ReportingOptions options) : IPdfEngineAdapter
{
    public ReportEngineKind EngineKind => ReportEngineKind.Gotenberg;

    /// <summary>
    /// Compila el reporte con Scriban y solicita la conversión a PDF (y opcionalmente PDF/A-2b) al contenedor
    /// sidecar Gotenberg 8 (MIT $0) mediante HTTP multipart/form-data.
    /// </summary>
    /// <param name="model">Modelo calculado del reporte.</param>
    /// <param name="correlationId">Correlación HTTP propagada hacia Gotenberg.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Bytes del PDF devuelto por Gotenberg y tipo MIME application/pdf.</returns>
    public async Task<(byte[] Content, string ContentType)> RenderAsync(
        ComputedReportModel model,
        string correlationId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.GotenbergBaseUrl))
            throw new InvalidOperationException("Reporting:GotenbergBaseUrl no está configurado en este ambiente.");

        var html = htmlCompiler.CompileHtml(model, correlationId);
        using var form = new MultipartFormDataContent();

        var htmlContent = new ByteArrayContent(Encoding.UTF8.GetBytes(html));
        htmlContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/html; charset=utf-8");
        form.Add(htmlContent, "files", "index.html");

        form.Add(new StringContent("true"), "printBackground");
        form.Add(new StringContent("true"), "preferCssPageSize");

        if (model.Definition.Orientation == ReportOrientation.Landscape)
            form.Add(new StringContent("true"), "landscape");

        if (!string.IsNullOrWhiteSpace(options.GotenbergPdfAFormat))
            form.Add(new StringContent(options.GotenbergPdfAFormat), "pdfa");

        var endpoint = new Uri(new Uri(options.GotenbergBaseUrl.TrimEnd('/') + "/"), "forms/chromium/convert/html");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = form };
        request.Headers.TryAddWithoutValidation("Gotenberg-Trace", correlationId);

        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var pdfBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return (pdfBytes, "application/pdf");
    }
}
