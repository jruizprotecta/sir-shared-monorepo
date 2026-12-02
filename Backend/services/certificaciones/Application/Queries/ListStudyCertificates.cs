using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Queries;

public sealed record ListStudyCertificatesQuery(string PolicyNumber, int BeneficiaryOrder)
    : IQuery<IReadOnlyList<StudyCertificate>>;

internal sealed class ListStudyCertificatesHandler(IStudyCertificateRepository repository)
    : IQueryHandler<ListStudyCertificatesQuery, IReadOnlyList<StudyCertificate>>
{

    /// <summary>
    /// Valida la identificación del beneficiario y consulta sus certificados de estudios.
    /// </summary>
    /// <param name="query">Póliza y orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Certificados encontrados; colección vacía si no hay coincidencias.</returns>
    public async Task<Result<IReadOnlyList<StudyCertificate>>> HandleAsync(
        ListStudyCertificatesQuery query,
        CancellationToken cancellationToken)
    {
        var policy = PolicyNumber.Create(query.PolicyNumber);
        if (policy.IsFailure) return policy.Error;

        var orderCheck = CertificateRules.ValidateBeneficiaryOrder(query.BeneficiaryOrder);
        if (orderCheck.IsFailure) return orderCheck.Error;

        return await repository.ListAsync(policy.Value, query.BeneficiaryOrder, cancellationToken);
    }
}
