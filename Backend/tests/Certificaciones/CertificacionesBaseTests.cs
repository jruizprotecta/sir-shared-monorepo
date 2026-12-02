using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api;
using SIR.Certificaciones.Application.Queries;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Tests;

public class CertificacionesBaseTests(CertificacionesBaseTests.Factory factory)
    : IClassFixture<CertificacionesBaseTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Security:Enabled", "true");
            builder.UseSetting("Security:Authority", "http://127.0.0.1:6105");
            builder.UseSetting("Security:Audience", "sir-api");

            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                });
                services.AddSingleton<IAuthenticationSchemeProvider, TestSchemeProvider>();
                services.AddTransient<TestJwtHandler>();
            });
        }
    }

    private sealed class TestSchemeProvider(IOptions<AuthenticationOptions> options) : AuthenticationSchemeProvider(options)
    {
        public override Task<AuthenticationScheme?> GetSchemeAsync(string name)
        {
            if (name == JwtBearerDefaults.AuthenticationScheme)
                return Task.FromResult<AuthenticationScheme?>(
                    new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, "TestJwt", typeof(TestJwtHandler)));
            return base.GetSchemeAsync(name);
        }
    }

    private sealed class TestJwtHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("Authorization", out var header)
                || !header.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new("sub", "sir-local-client"),
                new(SIRSecurity.ClientIdClaim, "sir-local-client"),
                new(SIRSecurity.ChannelClaim, "CORE"),
                new(SIRSecurity.ScopeClaim, "read:study-certificates"),
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private sealed record PingCommand(string Value) : ICommand;

    private sealed record EchoCommand(string Value) : ICommand<string>;

    private sealed class PingCommandHandler : ICommandHandler<PingCommand>
    {
        public Task<Result> HandleAsync(PingCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(string.IsNullOrWhiteSpace(command.Value)
                ? Result.Failure(Error.Validation("E-TST-0001", "Valor requerido."))
                : Result.Success());
    }

    private sealed class EchoCommandHandler : ICommandHandler<EchoCommand, string>
    {
        public Task<Result<string>> HandleAsync(EchoCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(command.Value.ToUpperInvariant()));
    }

    private static HttpRequestMessage AuthorizedGet(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test-token");
        request.Headers.Add("X-Correlation-ID", Guid.NewGuid().ToString());
        request.Headers.Add("X-Channel-ID", "CORE");
        return request;
    }

    [Fact]
    public async Task RequestDispatcher_despacha_queries_y_comandos_registrados_por_AddSIRHandlers()
    {
        var services = new ServiceCollection();
        services.AddSIRHandlers(typeof(CertificacionesBaseTests).Assembly);
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        var pingOk = await dispatcher.SendAsync(new PingCommand("ok"));
        Assert.True(pingOk.IsSuccess);

        var pingInvalid = await dispatcher.SendAsync(new PingCommand(""));
        Assert.True(pingInvalid.IsFailure);
        Assert.Equal("E-TST-0001", pingInvalid.Error.Code);

        var echo = await dispatcher.SendAsync(new EchoCommand("sir"));
        Assert.True(echo.IsSuccess);
        Assert.Equal("SIR", echo.Value);
    }

    [Fact]
    public async Task Consulta_demo_en_memoria_usa_dispatcher_y_responde_OkList_sin_paginacion()
    {
        var client = factory.CreateClient();

        var response = await client.SendAsync(
            AuthorizedGet("/v1/policies/0000000001/beneficiaries/1/study-certificates"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        Assert.Equal(2, data.GetArrayLength());

        var pagination = doc.RootElement.GetProperty("meta").GetProperty("pagination");
        Assert.Equal(1, pagination.GetProperty("current_page").GetInt32());
        Assert.Equal(2, pagination.GetProperty("items_per_page").GetInt32());
        Assert.Equal(2, pagination.GetProperty("total_items").GetInt32());
        Assert.Equal(1, pagination.GetProperty("total_pages").GetInt32());

        // StrictContract(AllowPagination = false) rechaza page_number en listados sin paginación
        var invalidQuery = await client.SendAsync(
            AuthorizedGet("/v1/policies/0000000001/beneficiaries/1/study-certificates?page_number=1"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuery.StatusCode);

        // OpenAPI y sondas responden 200
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        // Verificar también resolución directa de QueryAsync en el contenedor de Certificaciones
        using var scope = factory.Services.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();
        var queryResult = await dispatcher.QueryAsync(new ListStudyCertificatesQuery("0000000001", 1));
        Assert.True(queryResult.IsSuccess);
        Assert.Equal(2, queryResult.Value.Count);
    }
}
