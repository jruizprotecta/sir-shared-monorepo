using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace SIR.Certificaciones.Api.Contracts.Requests;

public sealed record ListStudyCertificatesRequest
{
    [FromRoute(Name = "policy_number")]
    [Required, RegularExpression("^[A-Za-z0-9-]{1,20}$")]
    public required string PolicyNumber { get; init; }

    [FromRoute(Name = "beneficiary_order")]
    [Range(1, int.MaxValue)]
    public required int BeneficiaryOrder { get; init; }
}
