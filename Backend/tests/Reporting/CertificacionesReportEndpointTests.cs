using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace SIR.Reporting.Tests;

public sealed class CertificacionesReportEndpointTests
{
    [Fact]
    public async Task DownloadStudyCertificatesReport_ReturnsValidPdfAndHtmlPreview()
    {
        using var factory = new WebApplicationFactory<SIR.Certificaciones.Api.Controllers.CertificacionesController>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Security:Enabled"] = "false",
                        ["SIR:RequireHttps"] = "false",
                    });
                });
            });

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Channel-ID", "CORE");
        client.DefaultRequestHeaders.Add("X-Correlation-ID", Guid.NewGuid().ToString("D"));

        // 1. Descarga PDF (Esquema 1 - MigraDoc)
        var pdfResponse = await client.GetAsync("/v1/policies/0000000001/beneficiaries/1/study-certificates/report?format=pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.Equal("application/pdf", pdfResponse.Content.Headers.ContentType?.MediaType);
        Assert.True(pdfResponse.Headers.Contains("X-Report-Engine"));
        Assert.True(pdfResponse.Headers.Contains("X-Report-Sha256"));

        var pdfBytes = await pdfResponse.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        var sampleDir = Environment.GetEnvironmentVariable("SIR_EXPORT_SAMPLES_DIR");
        if (!string.IsNullOrWhiteSpace(sampleDir))
        {
            Directory.CreateDirectory(sampleDir);
            File.WriteAllBytes(Path.Combine(sampleDir, "PP_RPT_ANTCERTIFICADO_v1.pdf"), pdfBytes);
        }

        // 2. Vista Previa HTML (Esquema 2 - Scriban)
        var htmlResponse = await client.GetAsync("/v1/policies/0000000001/beneficiaries/1/study-certificates/report?format=html");
        Assert.Equal(HttpStatusCode.OK, htmlResponse.StatusCode);
        Assert.Equal("text/html", htmlResponse.Content.Headers.ContentType?.MediaType);

        var html = await htmlResponse.Content.ReadAsStringAsync();
        Assert.Contains("INFORME DE ANTECEDENTES DE CERTIFICADOS DE ESTUDIOS", html);
        Assert.Contains("Instituto de ejemplo SIR", html);

        // 3. Validación estricta de formato inválido -> 400 Bad Request
        var badResponse = await client.GetAsync("/v1/policies/0000000001/beneficiaries/1/study-certificates/report?format=xlsx");
        Assert.Equal(HttpStatusCode.BadRequest, badResponse.StatusCode);
    }
}
