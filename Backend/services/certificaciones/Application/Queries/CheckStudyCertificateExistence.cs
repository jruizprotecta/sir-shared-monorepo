using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Queries;

public sealed record CheckStudyCertificateExistenceQuery(string PolicyNumber, int BeneficiaryOrder, DateOnly StartDate)
    : IQuery<CertificateExistence>;

internal sealed class CheckStudyCertificateExistenceHandler(IStudyCertificateRepository repository)
    : IQueryHandler<CheckStudyCertificateExistenceQuery, CertificateExistence>
{

    /// <summary>
    /// Valida la clave completa del certificado y comprueba su existencia.
    /// </summary>
    /// <param name="query">Póliza, orden del beneficiario y fecha de inicio.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Resultado con existencia o error 404/validación.</returns>
    public async Task<Result<CertificateExistence>> HandleAsync(
        CheckStudyCertificateExistenceQuery query,
        CancellationToken cancellationToken)
    {
        var policy = PolicyNumber.Create(query.PolicyNumber);
        if (policy.IsFailure) return policy.Error;

        var orderCheck = CertificateRules.ValidateBeneficiaryOrder(query.BeneficiaryOrder);
        if (orderCheck.IsFailure) return orderCheck.Error;

        var dateCheck = CertificateRules.ValidateDate(query.StartDate, CertificateErrors.InvalidStartDate);
        if (dateCheck.IsFailure) return dateCheck.Error;

        return await repository.CheckExistenceAsync(policy.Value, query.BeneficiaryOrder, query.StartDate, cancellationToken);
    }
}
