using Riok.Mapperly.Abstractions;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Domain;

namespace SIR.Certificaciones.Api;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Both, AutoUserMappings = false)]
public static partial class ContractMappings
{

    /// <summary>
    /// Convierte un certificado de dominio en su contrato de respuesta HTTP.
    /// </summary>
    /// <param name="certificate">Certificado devuelto por el caso de uso.</param>
    /// <returns>Contrato de respuesta independiente del dominio.</returns>
    public static partial StudyCertificateResponse ToResponse(StudyCertificate certificate);

    /// <summary>
    /// Convierte un registro de antecedentes del dominio en su contrato de respuesta HTTP.
    /// </summary>
    /// <param name="report">Antecedente devuelto por el caso de uso.</param>
    /// <returns>Contrato de respuesta independiente del dominio.</returns>
    public static partial CertificateReportResponse ToResponse(CertificateReportRecord report);

    /// <summary>
    /// Convierte un beneficiario adulto estudiante del dominio en su contrato de respuesta HTTP.
    /// </summary>
    /// <param name="beneficiary">Beneficiario devuelto por el caso de uso.</param>
    /// <returns>Contrato de respuesta independiente del dominio.</returns>
    public static partial AdultStudentBeneficiaryResponse ToResponse(AdultStudentBeneficiary beneficiary);

    /// <summary>
    /// Expone el indicador de existencia del certificado en la respuesta HTTP.
    /// </summary>
    /// <param name="existence">Resultado de existencia del caso de uso.</param>
    /// <returns>Contrato de respuesta con el indicador booleano.</returns>
    public static partial CertificateExistsResponse ToResponse(CertificateExistence existence);
}
