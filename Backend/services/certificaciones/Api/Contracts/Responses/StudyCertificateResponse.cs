namespace SIR.Certificaciones.Api.Contracts.Responses;

public sealed record StudyCertificateResponse(int CertificateId, string PolicyNumber, int BeneficiaryOrder,
    string InstitutionName, DateOnly StartDate, DateOnly EndDate, string Status);
