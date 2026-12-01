using SIR.Security.Application.Domain;
using SIR.Security.Application.Features.Tokens;
using SIR.Security.Application.Ports;
using SIR.Security.Infrastructure.Crypto;
using SIR.SharedKernel.Results;

namespace SIR.Security.Tests;

public class IssueTokenTests
{
    private const string Secret = "s3cr3t-de-prueba";

    private sealed class FakeStore : IApiClientStore
    {
        public ApiClient? Client { get; set; }
        public bool ChannelEnabled { get; set; } = true;
        public List<(string ClientId, long? SecretId, bool Success)> Attempts { get; } = [];

        public Task<bool> IsChannelEnabledAsync(string channelId, CancellationToken cancellationToken) => Task.FromResult(ChannelEnabled);

        public Task<ApiClient?> FindAsync(string clientId, CancellationToken cancellationToken) =>
            Task.FromResult(Client?.ClientId == clientId ? Client : null);

        public Task RegisterAttemptAsync(string clientId, long? secretId, bool success, string? clientIp,
            CancellationToken cancellationToken)
        {
            Attempts.Add((clientId, secretId, success));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeIssuer : ITokenIssuer
    {
        public AccessToken Issue(ApiClient client, DateTimeOffset now) =>
            new("jwt", now.AddMinutes(client.EffectiveTtlMinutes), client.Scopes);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly byte[] Salt = Pbkdf2.GenerateSalt();
    private static readonly byte[] Hash = Pbkdf2.Hash(Secret, Salt, 1000);

    private static ApiClient Client(bool enabled = true, bool locked = false, string channel = "CORE") => new()
    {
        ClientId = "sir-local-client",
        ChannelId = channel,
        AccessTokenTtlMinutes = 30,
        Enabled = enabled,
        ChannelEnabled = true,
        IsLocked = locked,
        Secrets = [new ClientSecret(7, Hash, Salt, 1000)],
        Scopes = ["read:study-certificates", "write:study-certificates"],
    };

    private static (IssueTokenHandler Handler, FakeStore Store) Build(ApiClient? client)
    {
        var store = new FakeStore { Client = client };
        var time = new FixedTime(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        return (new IssueTokenHandler(store, new Pbkdf2SecretHasher(), new FakeIssuer(), time), store);
    }

    [Fact]
    public async Task Credenciales_validas_emiten_token_con_permisos_y_registran_exito()
    {
        var (handler, store) = Build(Client());

        var result = await handler.HandleAsync(new IssueTokenCommand("sir-local-client", Secret, "core", "10.0.0.1"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("Bearer", result.Value.TokenType);
        Assert.Equal(1800, result.Value.ExpiresIn);
        Assert.Equal("read:study-certificates write:study-certificates", result.Value.Scope);
        Assert.Equal(("sir-local-client", (long?)7, true), Assert.Single(store.Attempts));
    }

    [Fact]
    public async Task Secreto_incorrecto_responde_401_y_registra_fallo()
    {
        var (handler, store) = Build(Client());

        var result = await handler.HandleAsync(new IssueTokenCommand("sir-local-client", "otro", "CORE", null), default);

        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Equal(("sir-local-client", (long?)null, false), Assert.Single(store.Attempts));
    }

    [Theory]
    [InlineData(false, false, "CORE")] // cliente deshabilitado
    [InlineData(true, true, "CORE")]   // bloqueado por intentos
    [InlineData(true, false, "MDX")]   // X-Channel-ID distinto al canal del cliente
    public async Task Cliente_no_habilitado_para_el_canal_responde_401(bool enabled, bool locked, string clientChannel)
    {
        var (handler, _) = Build(Client(enabled, locked, clientChannel));

        var result = await handler.HandleAsync(new IssueTokenCommand("sir-local-client", Secret, "CORE", null), default);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task Cliente_inexistente_responde_el_mismo_401_sin_registrar_intento()
    {
        var (handler, store) = Build(null);

        var result = await handler.HandleAsync(new IssueTokenCommand("no-existe", Secret, "CORE", null), default);

        Assert.Equal(IssueTokenHandler.InvalidClient, result.Error);
        Assert.Empty(store.Attempts);
    }

    [Fact]
    public void Pbkdf2_es_compatible_con_el_formato_de_la_BD()
    {
        var salt = Pbkdf2.GenerateSalt();
        var hash = Pbkdf2.Hash("abc", salt, Pbkdf2.DefaultIterations);

        Assert.Equal(16, salt.Length);
        Assert.Equal(32, hash.Length);
        Assert.True(Pbkdf2.Verify("abc", salt, Pbkdf2.DefaultIterations, hash));
        Assert.False(Pbkdf2.Verify("abd", salt, Pbkdf2.DefaultIterations, hash));
    }
}
