using System.ComponentModel.DataAnnotations;

namespace SIR.Security.Api.Contracts;

public sealed record TokenRequest
{
    [Required, StringLength(50)]
    public required string ClientId { get; init; }

    [Required, StringLength(200)]
    public required string ClientSecret { get; init; }
}
