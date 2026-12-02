using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace SIR.Certificaciones.Api.Contracts.Requests;

public sealed record GetStudyCertificateRequest
{
    [FromRoute(Name = "policy_number")]
    [Required, RegularExpression("^[0-9]{1,10}$")]
    public required string PolicyNumber { get; init; }

    [FromRoute(Name = "beneficiary_order")]
    [Range(-99, 99)]
    public required int BeneficiaryOrder { get; init; }

    [FromRoute(Name = "start_date")]
    public required DateOnly StartDate { get; init; }
}
