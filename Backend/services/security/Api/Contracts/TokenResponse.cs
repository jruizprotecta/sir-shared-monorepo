namespace SIR.Security.Api.Contracts;

public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn, DateTimeOffset ExpiresAt, string Scope);
