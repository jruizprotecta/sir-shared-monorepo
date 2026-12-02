namespace SIR.Certificaciones.Api.Contracts.Responses;

public sealed record CertificateExistsResponse(bool Exists);

public sealed record CertificateReportResponse
{
    public string? PolicyNumber { get; init; }
    public decimal? EndorsementNumber { get; init; }
    public decimal? BeneficiaryOrder { get; init; }
    public string? TypeCode { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public DateOnly? ReceptionDate { get; init; }
    public DateOnly? EntryDate { get; init; }
    public DateOnly? EffectiveDate { get; init; }
    public string? InstitutionName { get; init; }
    public string? RecalculationIndicator { get; init; }
    public bool? DniCheck { get; init; }
    public bool? DjuCheck { get; init; }
    public bool? PesCheck { get; init; }
    public bool? BnoCheck { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record AdultStudentBeneficiaryResponse
{
    public string? PolicyNumber { get; init; }
    public string? PensionTypeCode { get; init; }
    public decimal? BeneficiaryOrder { get; init; }
    public string? FullName { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? Age { get; init; }
    public bool? IsActive { get; init; }
    public bool? DniCheck { get; init; }
    public bool? DjuCheck { get; init; }
    public bool? PesCheck { get; init; }
    public bool? BnoCheck { get; init; }
    public string? TypeCode { get; init; }
}
