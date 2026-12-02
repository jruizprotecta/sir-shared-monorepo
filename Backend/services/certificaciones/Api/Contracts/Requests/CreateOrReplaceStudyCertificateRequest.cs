using System.ComponentModel.DataAnnotations;

namespace SIR.Certificaciones.Api.Contracts.Requests;

public sealed record CreateOrReplaceStudyCertificateRequest
{
    public required DateOnly EndDate { get; init; }

    [Range(-999, 999)]
    public required int EndorsementNumber { get; init; }

    [Required, StringLength(50, MinimumLength = 1)]
    public required string InstitutionName { get; init; }

    public required DateOnly ReceptionDate { get; init; }

    public required DateOnly EffectiveDate { get; init; }

    public required bool DniCheck { get; init; }

    public required bool DjuCheck { get; init; }

    public required bool PesCheck { get; init; }

    public required bool BnoCheck { get; init; }

    public required bool IsActive { get; init; }

    public required DateOnly MaxContinuityDate { get; init; }
}
