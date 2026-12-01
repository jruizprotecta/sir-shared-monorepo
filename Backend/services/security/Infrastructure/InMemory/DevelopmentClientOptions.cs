namespace SIR.Security.Infrastructure.InMemory;

public sealed class DevelopmentClientOptions
{
    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";

    public string ChannelId { get; set; } = "CORE";

    public int AccessTokenTtlMinutes { get; set; } = 30;

    public string[] Scopes { get; set; } = [];
}
