using Riok.Mapperly.Abstractions;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Domain;

namespace SIR.Certificaciones.Api;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Both, AutoUserMappings = false)]
public static partial class ContractMappings
{

    /// <summary>
    /// Convierte un certificado de dominio en su respuesta HTTP.
    /// </summary>
    /// <param name="certificate">Certificado devuelto por el caso de uso.</param>
    /// <returns>Contrato independiente del modelo de dominio.</returns>
    public static partial StudyCertificateResponse ToResponse(StudyCertificate certificate);
}
