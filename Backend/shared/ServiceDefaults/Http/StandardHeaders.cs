namespace SIR.ServiceDefaults.Http;

public static class StandardHeaders
{
    public const string CorrelationId = "X-Correlation-ID";

    public const string ChannelId = "X-Channel-ID";

    public const string UserId = "X-User-ID";

    public const int UserIdMaxLength = 10;
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SkipStandardHeadersAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresUserIdAttribute : Attribute;
