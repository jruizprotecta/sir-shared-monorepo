namespace SIR.Certificaciones.Api.Contracts.Responses;

public sealed record StudyCertificateResponse
{
    public string? PolicyNumber { get; init; }
    public decimal? EndorsementNumber { get; init; }
    public decimal? BeneficiaryOrder { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? FrequencyCode { get; init; }
    public string? InstitutionName { get; init; }
    public DateOnly? ReceptionDate { get; init; }
    public DateOnly? EntryDate { get; init; }
    public DateOnly? EffectiveDate { get; init; }
    public bool? DniCheck { get; init; }
    public bool? DjuCheck { get; init; }
    public bool? PesCheck { get; init; }
    public bool? BnoCheck { get; init; }
    public bool? IsActive { get; init; }
    public DateOnly? MaxContinuityDate { get; init; }
    public decimal? LoadNumber { get; init; }
}
