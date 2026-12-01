using SIR.Certificaciones.Domain;

namespace SIR.Certificaciones.Application.Ports;

public interface IStudyCertificateRepository
{

    /// <summary>
    /// Busca certificados correspondientes a una póliza y un beneficiario.
    /// </summary>
    /// <param name="policyNumber">Número de póliza que se desea consultar.</param>
    /// <param name="beneficiaryOrder">Orden positivo del beneficiario dentro de la póliza.</param>
    /// <param name="cancellationToken">Señal de cancelación de la consulta.</param>
    /// <returns>Certificados encontrados; una colección vacía cuando no existen coincidencias.</returns>
    Task<IReadOnlyList<StudyCertificate>> ListAsync(string policyNumber, int beneficiaryOrder, CancellationToken cancellationToken);
}
