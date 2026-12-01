namespace SIR.Certificaciones.Domain;

public sealed record StudyCertificate(int CertificateId, string PolicyNumber, int BeneficiaryOrder,
    string InstitutionName, DateOnly StartDate, DateOnly EndDate, string Status);
