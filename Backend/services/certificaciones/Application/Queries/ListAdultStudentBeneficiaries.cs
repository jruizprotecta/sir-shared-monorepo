using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Queries;

public sealed record ListAdultStudentBeneficiariesQuery : IQuery<IReadOnlyList<AdultStudentBeneficiary>>;

internal sealed class ListAdultStudentBeneficiariesHandler(IStudyCertificateRepository repository)
    : IQueryHandler<ListAdultStudentBeneficiariesQuery, IReadOnlyList<AdultStudentBeneficiary>>
{

    /// <summary>
    /// Consulta el listado de beneficiarios adultos con estudios registrados.
    /// </summary>
    /// <param name="query">Consulta sin filtros de negocio.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Colección de beneficiarios adultos estudiantes o error controlado.</returns>
    public Task<Result<IReadOnlyList<AdultStudentBeneficiary>>> HandleAsync(
        ListAdultStudentBeneficiariesQuery query,
        CancellationToken cancellationToken) =>
        repository.ListAdultStudentBeneficiariesAsync(cancellationToken);
}
