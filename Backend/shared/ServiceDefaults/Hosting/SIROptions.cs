namespace SIR.ServiceDefaults.Hosting;

public sealed class SIROptions
{
    public const string SectionName = "SIR";

    public string[] AllowedChannels { get; set; } = ["BRK", "MDX", "CORE"];

    public string[] CorsOrigins { get; set; } = [];

    public bool? EnableApiReference { get; set; }

    public bool RequireHttps { get; set; } = true;

    public string TokenUrl { get; set; } = "http://127.0.0.1:6100/v1/security/tokens";
}
