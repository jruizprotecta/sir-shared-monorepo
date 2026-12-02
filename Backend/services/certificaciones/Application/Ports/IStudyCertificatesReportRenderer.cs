using SIR.Certificaciones.Domain;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Application.Ports;

public sealed record StudyCertificatesReportFile(
    byte[] Content,
    string ContentType,
    string FileName,
    string EngineUsed,
    long DurationMs,
    string Sha256);

public interface IStudyCertificatesReportRenderer
{
    /// <summary>
    /// Renderiza el reporte oficial de certificados de estudios (PDF o vista previa HTML) en memoria.
    /// </summary>
    /// <param name="policyNumber">Número de póliza.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="certificates">Certificados obtenidos del repositorio.</param>
    /// <param name="format">Formato solicitado: pdf o html.</param>
    /// <param name="engine">Motor solicitado opcionalmente: migradoc o gotenberg.</param>
    /// <param name="correlationId">Correlación HTTP de trazabilidad.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Archivo generado o error controlado.</returns>
    Task<Result<StudyCertificatesReportFile>> RenderAsync(
        string policyNumber,
        int beneficiaryOrder,
        IReadOnlyList<StudyCertificate> certificates,
        string format,
        string? engine,
        string? correlationId,
        CancellationToken cancellationToken);
}
