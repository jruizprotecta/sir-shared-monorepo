namespace SIR.SharedKernel.Context;

public interface IRequestContext
{
    string CorrelationId { get; }

    string? ChannelId { get; }

    string? UserId { get; }

    string? ClientId { get; }

    string? AccessToken { get; }
}
