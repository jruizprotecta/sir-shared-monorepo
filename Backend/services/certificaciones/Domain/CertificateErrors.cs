using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Domain;

public static class CertificateErrors
{
    public const string Scope = "CER";

    public static readonly Error InvalidPolicyNumber =
        Error.Validation("E-CER-0001", "policy_number debe contener de 1 a 10 dígitos.");

    public static readonly Error InvalidBeneficiaryOrder =
        Error.Validation("E-CER-0002", "beneficiary_order debe estar entre -99 y 99.");

    public static readonly Error InvalidStartDate =
        Error.Validation("E-CER-0003", "start_date debe ser una fecha válida desde 1900-01-01.");

    public static readonly Error InvalidEndDate =
        Error.Validation("E-CER-0004", "end_date debe ser una fecha válida desde 1900-01-01 y no puede preceder a start_date.");

    public static readonly Error InvalidEndorsementNumber =
        Error.Validation("E-CER-0005", "endorsement_number debe estar entre -999 y 999.");

    public static readonly Error InvalidInstitutionName =
        Error.Validation("E-CER-0006", "institution_name es obligatorio y no puede exceder 50 caracteres ni 50 bytes UTF-8.");

    public static readonly Error InvalidReceptionDate =
        Error.Validation("E-CER-0007", "reception_date debe ser una fecha válida desde 1900-01-01.");

    public static readonly Error InvalidEffectiveDate =
        Error.Validation("E-CER-0008", "effective_date debe ser una fecha válida desde 1900-01-01.");

    public static readonly Error InvalidMaxContinuityDate =
        Error.Validation("E-CER-0009", "max_continuity_date debe ser una fecha válida desde 1900-01-01 y no puede preceder a start_date.");

    public static readonly Error InvalidAuditUser =
        Error.Validation("E-CER-0010", "audit_user es obligatorio y no puede exceder 10 caracteres ni 10 bytes UTF-8.");

    public static readonly Error CertificateNotFound =
        Error.NotFound(ErrorCodes.NotFound(Scope), "No existe el certificado de estudios.");

    public static readonly Error ReadAfterWriteFailed =
        Error.Failure("E-CER-0501", "Se ejecutó el guardado pero no se pudo recuperar un único certificado. Consulte antes de reintentar.");
}
