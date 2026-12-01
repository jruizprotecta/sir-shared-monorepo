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
    internal static readonly Error InvalidBeneficiaryOrder =
        Error.Validation("E-CER-0001", "beneficiary_order debe ser un número positivo.");

    /// <summary>
    /// Valida la identificación del beneficiario y consulta sus certificados.
    /// </summary>
    /// <param name="query">Póliza y orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Certificados encontrados; colección vacía si no hay coincidencias.</returns>
    public async Task<Result<IReadOnlyList<StudyCertificate>>> HandleAsync(ListStudyCertificatesQuery query,
        CancellationToken cancellationToken)
    {
        if (query.BeneficiaryOrder < 1) return InvalidBeneficiaryOrder;
        var certificates = await repository.ListAsync(query.PolicyNumber, query.BeneficiaryOrder, cancellationToken);
        return Result.Success(certificates);
    }
}
