namespace SIR.ServiceDefaults.Security;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public bool Enabled { get; set; }

    public bool AllowDisabledOutsideDevelopment { get; set; }

    public string? Authority { get; set; }

    public string Audience { get; set; } = "sir-api";

    public int ClockSkewSeconds { get; set; } = 30;

    public Dictionary<string, string> AuditUsers { get; set; } = new(StringComparer.Ordinal);
}
