using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Queries;

public sealed record ListCertificateReportsQuery(string PolicyNumber, int BeneficiaryOrder)
    : IQuery<IReadOnlyList<CertificateReportRecord>>;

internal sealed class ListCertificateReportsHandler(IStudyCertificateRepository repository)
    : IQueryHandler<ListCertificateReportsQuery, IReadOnlyList<CertificateReportRecord>>
{

    /// <summary>
    /// Valida la póliza y el orden antes de consultar los antecedentes del reporte de certificados.
    /// </summary>
    /// <param name="query">Póliza y orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Colección de antecedentes del beneficiario o error controlado.</returns>
    public async Task<Result<IReadOnlyList<CertificateReportRecord>>> HandleAsync(
        ListCertificateReportsQuery query,
        CancellationToken cancellationToken)
    {
        var policy = PolicyNumber.Create(query.PolicyNumber);
        if (policy.IsFailure) return policy.Error;

        var orderCheck = CertificateRules.ValidateBeneficiaryOrder(query.BeneficiaryOrder);
        if (orderCheck.IsFailure) return orderCheck.Error;

        return await repository.ListReportsAsync(policy.Value, query.BeneficiaryOrder, cancellationToken);
    }
}
