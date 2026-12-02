namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;

public sealed record ListStudyCertificatesInput
{
    public required string PolicyNumber { get; init; }
    public required decimal BeneficiaryOrder { get; init; }
}
