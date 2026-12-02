using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Queries;

public sealed record GenerateStudyCertificatesReportQuery(
    string PolicyNumber,
    int BeneficiaryOrder,
    string Format,
    string? Engine,
    string? CorrelationId) : IQuery<StudyCertificatesReportFile>;

internal sealed class GenerateStudyCertificatesReportHandler(
    IStudyCertificateRepository repository,
    IStudyCertificatesReportRenderer renderer)
    : IQueryHandler<GenerateStudyCertificatesReportQuery, StudyCertificatesReportFile>
{
    private static readonly Error InvalidFormat =
        Error.Validation("E-CER-0002", "format debe ser 'pdf' o 'html'.");

    private static readonly Error InvalidEngine =
        Error.Validation("E-CER-0003", "engine debe ser 'migradoc' o 'gotenberg'.");

    /// <summary>
    /// Consulta los certificados de estudios y delega la generación del reporte PDF o vista previa HTML.
    /// </summary>
    /// <param name="query">Parámetros del beneficiario y formato del reporte.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Documento generado o error de validación/renderizado.</returns>
    public async Task<Result<StudyCertificatesReportFile>> HandleAsync(
        GenerateStudyCertificatesReportQuery query,
        CancellationToken cancellationToken)
    {
        if (query.BeneficiaryOrder < 1)
            return ListStudyCertificatesHandler.InvalidBeneficiaryOrder;

        var format = string.IsNullOrWhiteSpace(query.Format) ? "pdf" : query.Format.Trim().ToLowerInvariant();
        if (format is not ("pdf" or "html"))
            return InvalidFormat;

        string? engine = null;
        if (!string.IsNullOrWhiteSpace(query.Engine))
        {
            engine = query.Engine.Trim().ToLowerInvariant();
            if (engine is not ("migradoc" or "gotenberg"))
                return InvalidEngine;
        }

        var certificates = await repository.ListAsync(query.PolicyNumber, query.BeneficiaryOrder, cancellationToken);
        return await renderer.RenderAsync(
            query.PolicyNumber,
            query.BeneficiaryOrder,
            certificates,
            format,
            engine,
            query.CorrelationId,
            cancellationToken);
    }
}
