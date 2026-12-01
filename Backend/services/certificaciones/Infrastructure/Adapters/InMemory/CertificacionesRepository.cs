using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;

namespace SIR.Certificaciones.Infrastructure.Adapters.InMemory;

public sealed class CertificacionesRepository : IStudyCertificateRepository
{
    private static readonly StudyCertificate[] Certificates =
    [
        new(1001, "0000000001", 1, "Instituto de ejemplo SIR", new DateOnly(2026, 3, 1), new DateOnly(2026, 7, 31), "Registered"),
        new(1002, "0000000001", 1, "Instituto de ejemplo SIR", new DateOnly(2026, 8, 1), new DateOnly(2026, 12, 31), "Registered"),
    ];

    /// <summary>
    /// Filtra una colección en memoria por póliza y beneficiario.
    /// </summary>
    /// <param name="policyNumber">Número de póliza buscado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario buscado.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Una nueva colección con las coincidencias encontradas.</returns>
    public Task<IReadOnlyList<StudyCertificate>> ListAsync(string policyNumber, int beneficiaryOrder,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<StudyCertificate> matches = Certificates
            .Where(item => item.PolicyNumber == policyNumber && item.BeneficiaryOrder == beneficiaryOrder).ToArray();
        return Task.FromResult(matches);
    }
}
