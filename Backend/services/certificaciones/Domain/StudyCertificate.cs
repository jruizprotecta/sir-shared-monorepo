using System.Text;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Domain;

public static class CertificateRules
{
    public static readonly DateOnly MinDate = new(1900, 1, 1);

    /// <summary>
    /// Valida el rango permitido del orden de beneficiario (-99 a 99).
    /// </summary>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <returns>Resultado exitoso o error de validación.</returns>
    public static Result ValidateBeneficiaryOrder(int beneficiaryOrder) =>
        beneficiaryOrder is < -99 or > 99 ? CertificateErrors.InvalidBeneficiaryOrder : Result.Success();

    /// <summary>
    /// Valida que la fecha sea igual o posterior al 1 de enero de 1900.
    /// </summary>
    /// <param name="date">Fecha a validar.</param>
    /// <param name="error">Error a devolver en caso de incumplimiento.</param>
    /// <returns>Resultado exitoso o el error indicado.</returns>
    public static Result ValidateDate(DateOnly date, Error error) =>
        date < MinDate ? error : Result.Success();
}

public sealed record StudyCertificate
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

public sealed record StudyCertificateDraft
{
    public PolicyNumber Policy { get; }
    public int BeneficiaryOrder { get; }
    public DateOnly StartDate { get; }
    public DateOnly EndDate { get; }
    public int EndorsementNumber { get; }
    public string InstitutionName { get; }
    public DateOnly ReceptionDate { get; }
    public DateOnly EffectiveDate { get; }
    public bool DniCheck { get; }
    public bool DjuCheck { get; }
    public bool PesCheck { get; }
    public bool BnoCheck { get; }
    public bool IsActive { get; }
    public DateOnly MaxContinuityDate { get; }
    public string AuditUser { get; }

    private StudyCertificateDraft(
        PolicyNumber policy,
        int beneficiaryOrder,
        DateOnly startDate,
        DateOnly endDate,
        int endorsementNumber,
        string institutionName,
        DateOnly receptionDate,
        DateOnly effectiveDate,
        bool dniCheck,
        bool djuCheck,
        bool pesCheck,
        bool bnoCheck,
        bool isActive,
        DateOnly maxContinuityDate,
        string auditUser)
    {
        Policy = policy;
        BeneficiaryOrder = beneficiaryOrder;
        StartDate = startDate;
        EndDate = endDate;
        EndorsementNumber = endorsementNumber;
        InstitutionName = institutionName;
        ReceptionDate = receptionDate;
        EffectiveDate = effectiveDate;
        DniCheck = dniCheck;
        DjuCheck = djuCheck;
        PesCheck = pesCheck;
        BnoCheck = bnoCheck;
        IsActive = isActive;
        MaxContinuityDate = maxContinuityDate;
        AuditUser = auditUser;
    }

    /// <summary>
    /// Valida vigencia, rangos, institución y auditoría para registrar o reemplazar un certificado de estudios.
    /// </summary>
    /// <param name="policyNumber">Número de póliza de 1 a 10 dígitos.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario entre -99 y 99.</param>
    /// <param name="startDate">Fecha de inicio de vigencia.</param>
    /// <param name="endDate">Fecha de término igual o posterior al inicio.</param>
    /// <param name="endorsementNumber">Número de endoso entre -999 y 999.</param>
    /// <param name="institutionName">Institución educativa (hasta 50 caracteres y 50 bytes UTF-8).</param>
    /// <param name="receptionDate">Fecha de recepción en compañía.</param>
    /// <param name="effectiveDate">Fecha de efecto.</param>
    /// <param name="dniCheck">Indicador de presentación de DNI.</param>
    /// <param name="djuCheck">Indicador de declaración jurada.</param>
    /// <param name="pesCheck">Indicador de plan de estudios.</param>
    /// <param name="bnoCheck">Indicador de boleta de notas.</param>
    /// <param name="isActive">Indicador de estado activo.</param>
    /// <param name="maxContinuityDate">Fecha máxima de continuidad igual o posterior al inicio.</param>
    /// <param name="auditUser">Usuario técnico de auditoría (hasta 10 caracteres y 10 bytes UTF-8).</param>
    /// <returns>Borrador validado del certificado o error de validación.</returns>
    public static Result<StudyCertificateDraft> Create(
        string? policyNumber,
        int beneficiaryOrder,
        DateOnly startDate,
        DateOnly endDate,
        int endorsementNumber,
        string? institutionName,
        DateOnly receptionDate,
        DateOnly effectiveDate,
        bool dniCheck,
        bool djuCheck,
        bool pesCheck,
        bool bnoCheck,
        bool isActive,
        DateOnly maxContinuityDate,
        string? auditUser)
    {
        var policyResult = PolicyNumber.Create(policyNumber);
        if (policyResult.IsFailure) return policyResult.Error;

        var orderCheck = CertificateRules.ValidateBeneficiaryOrder(beneficiaryOrder);
        if (orderCheck.IsFailure) return orderCheck.Error;

        if (startDate < CertificateRules.MinDate) return CertificateErrors.InvalidStartDate;
        if (endDate < CertificateRules.MinDate || endDate < startDate) return CertificateErrors.InvalidEndDate;
        if (endorsementNumber is < -999 or > 999) return CertificateErrors.InvalidEndorsementNumber;

        if (string.IsNullOrWhiteSpace(institutionName) || institutionName.Length > 50)
            return CertificateErrors.InvalidInstitutionName;
        var normalizedInstitution = institutionName.Trim().ToUpperInvariant();
        if (normalizedInstitution.Length > 50 || Encoding.UTF8.GetByteCount(normalizedInstitution) > 50)
            return CertificateErrors.InvalidInstitutionName;

        if (receptionDate < CertificateRules.MinDate) return CertificateErrors.InvalidReceptionDate;
        if (effectiveDate < CertificateRules.MinDate) return CertificateErrors.InvalidEffectiveDate;
        if (maxContinuityDate < CertificateRules.MinDate || maxContinuityDate < startDate)
            return CertificateErrors.InvalidMaxContinuityDate;

        if (string.IsNullOrWhiteSpace(auditUser) || auditUser.Length > 10)
            return CertificateErrors.InvalidAuditUser;
        var normalizedAuditUser = auditUser.Trim();
        if (Encoding.UTF8.GetByteCount(normalizedAuditUser) > 10)
            return CertificateErrors.InvalidAuditUser;

        return Result.Success(new StudyCertificateDraft(
            policyResult.Value,
            beneficiaryOrder,
            startDate,
            endDate,
            endorsementNumber,
            normalizedInstitution,
            receptionDate,
            effectiveDate,
            dniCheck,
            djuCheck,
            pesCheck,
            bnoCheck,
            isActive,
            maxContinuityDate,
            normalizedAuditUser));
    }
}

public sealed record CertificateReportRecord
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

public sealed record AdultStudentBeneficiary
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

public sealed record CertificateExistence(bool Exists);
