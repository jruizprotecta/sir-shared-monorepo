using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Ports;

public interface IStudyCertificateRepository
{

    /// <summary>
    /// Lista los certificados de estudios registrados para una póliza y orden de beneficiario.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Colección de certificados o error controlado del origen.</returns>
    Task<Result<IReadOnlyList<StudyCertificate>>> ListAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        CancellationToken cancellationToken);

    /// <summary>
    /// Comprueba si existe un certificado de estudios para la clave indicada.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="startDate">Fecha de inicio del certificado.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Indicador de existencia o error 404/controlado si no existe.</returns>
    Task<Result<CertificateExistence>> CheckExistenceAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        DateOnly startDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lista los antecedentes de certificados del beneficiario usados para reporte.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Colección de antecedentes o error controlado del origen.</returns>
    Task<Result<IReadOnlyList<CertificateReportRecord>>> ListReportsAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        CancellationToken cancellationToken);

    /// <summary>
    /// Registra o reemplaza un certificado de estudios y relee el registro persistido en la misma transacción.
    /// </summary>
    /// <param name="draft">Datos validados del certificado y usuario técnico de auditoría.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Certificado persistido o error controlado.</returns>
    Task<Result<StudyCertificate>> UpsertAsync(
        StudyCertificateDraft draft,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lista los beneficiarios mayores de 18 años con estudios registrados.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Colección de beneficiarios adultos estudiantes o error controlado.</returns>
    Task<Result<IReadOnlyList<AdultStudentBeneficiary>>> ListAdultStudentBeneficiariesAsync(
        CancellationToken cancellationToken);
}
