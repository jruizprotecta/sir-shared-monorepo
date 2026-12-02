using System.Reflection;
using System.Text;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Schema;
using SIR.SharedKernel.Results;
using SIR.SharedKernel.Time;

namespace SIR.Certificaciones.Infrastructure.Adapters.Reporting;

public sealed class CertificacionesReportRenderer(IPdfReportGenerator generator) : IStudyCertificatesReportRenderer
{
    private static readonly Lazy<ReportDefinition> Definition = new(LoadDefinition);

    /// <summary>
    /// Genera el PDF o vista previa HTML de los certificados de estudios usando el motor transversal SIR.Reporting.
    /// </summary>
    /// <param name="policyNumber">Número de póliza.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="certificates">Colección en memoria de certificados.</param>
    /// <param name="format">Formato solicitado: pdf o html.</param>
    /// <param name="engine">Motor opcional: migradoc o gotenberg.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Documento generado o error controlado.</returns>
    public async Task<Result<StudyCertificatesReportFile>> RenderAsync(
        string policyNumber,
        int beneficiaryOrder,
        IReadOnlyList<StudyCertificate> certificates,
        string format,
        string? engine,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        var outputFormat = format == "html" ? ReportOutputFormat.Html : ReportOutputFormat.Pdf;
        ReportEngineKind? engineKind = engine switch
        {
            "migradoc" => ReportEngineKind.MigraDoc,
            "gotenberg" => ReportEngineKind.Gotenberg,
            _ => null,
        };

        var parameters = new Dictionary<string, string?>
        {
            ["policy_number"] = policyNumber,
            ["beneficiary_order"] = beneficiaryOrder.ToString(),
            ["total_certificates"] = certificates.Count.ToString(),
            ["issue_date"] = LimaTime.Now(TimeProvider.System).ToString("yyyy-MM-dd"),
        };

        var rendered = await generator.GenerateAsync(
            Definition.Value,
            certificates,
            parameters,
            outputFormat,
            engineKind,
            correlationId,
            allowAsyncQueue: false,
            cancellationToken);

        return rendered.Map(output => new StudyCertificatesReportFile(
            output.Content,
            output.ContentType,
            output.FileName,
            output.EngineUsed.ToString().ToLowerInvariant(),
            output.DurationMs,
            output.Sha256));
    }

    /// <summary>
    /// Carga la definición declarativa versionada (.report.json) embebida en el ensamblado del microservicio.
    /// </summary>
    /// <returns>Definición del reporte de certificados de estudios.</returns>
    private static ReportDefinition LoadDefinition()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resource = "SIR.Certificaciones.Infrastructure.Adapters.Reporting.Definitions.PP_RPT_ANTCERTIFICADO.v1.report.json";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"No se encontró la definición embebida {resource}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return ReportDefinition.FromJson(reader.ReadToEnd());
    }
}
