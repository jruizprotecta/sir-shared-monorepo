namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;

public sealed record ListCertificateReportsInput
{
    public required string PolicyNumber { get; init; }
    public required decimal BeneficiaryOrder { get; init; }
}
