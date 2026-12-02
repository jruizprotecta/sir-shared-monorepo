namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;

public sealed record CreateOrReplaceStudyCertificateInput
{
    public required string PolicyNumber { get; init; }
    public required decimal BeneficiaryOrder { get; init; }
    public required string StartDate { get; init; }
    public required string EndDate { get; init; }
    public required decimal EndorsementNumber { get; init; }
    public required string InstitutionName { get; init; }
    public required string ReceptionDate { get; init; }
    public required string EffectiveDate { get; init; }
    public required string AuditUser { get; init; }
    public required decimal DniCheck { get; init; }
    public required decimal DjuCheck { get; init; }
    public required decimal PesCheck { get; init; }
    public required decimal BnoCheck { get; init; }
    public required decimal IsActive { get; init; }
    public required string MaxContinuityDate { get; init; }
}
