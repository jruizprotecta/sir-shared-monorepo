namespace SIR.Security.Application.Domain;

public sealed record ClientSecret(long SecretId, byte[] Hash, byte[] Salt, int Iterations);

public sealed class ApiClient
{
    public const int DefaultTtlMinutes = 30;

    public required string ClientId { get; init; }

    public required string ChannelId { get; init; }

    public int AccessTokenTtlMinutes { get; init; } = DefaultTtlMinutes;

    public bool Enabled { get; init; }

    public bool ChannelEnabled { get; init; }

    public bool IsLocked { get; init; }

    public IReadOnlyList<ClientSecret> Secrets { get; init; } = [];

    public IReadOnlyList<string> Scopes { get; init; } = [];

    public bool CanRequestTokens => Enabled && ChannelEnabled && !IsLocked;

    /// <summary>
    /// Comprueba la pertenencia del cliente al canal solicitado.
    /// </summary>
    /// <param name="channelId">Canal que se compara sin distinguir mayúsculas.</param>
    /// <returns>Verdadero cuando coincide con el canal registrado.</returns>
    public bool BelongsTo(string? channelId) =>
        string.Equals(ChannelId.Trim(), channelId?.Trim(), StringComparison.OrdinalIgnoreCase);

    public int EffectiveTtlMinutes => AccessTokenTtlMinutes is >= 5 and <= 60 ? AccessTokenTtlMinutes : DefaultTtlMinutes;
}
