namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;

public sealed record CheckStudyCertificateExistenceInput
{
    public required string PolicyNumber { get; init; }
    public required decimal BeneficiaryOrder { get; init; }
    public required string StartDate { get; init; }
}
