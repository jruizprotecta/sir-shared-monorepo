using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SIR.Security.Api;

namespace SIR.Security.Tests;

public class TokenEndpointTests(TokenEndpointTests.Factory factory) : IClassFixture<TokenEndpointTests.Factory>
{
    private const string Issuer = "http://127.0.0.1:6105";
    private const string ClientId = "sir-local-client";
    private const string ClientSecret = "secreto-de-pruebas-con-mas-de-32-caracteres";

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("SecurityApi:Store", "InMemory");
            builder.UseSetting("SecurityApi:Issuer", Issuer);
            builder.UseSetting("SecurityApi:Signing:Source", "Ephemeral");
            builder.UseSetting("SecurityApi:DevelopmentClient:ClientId", ClientId);
            builder.UseSetting("SecurityApi:DevelopmentClient:ClientSecret", ClientSecret);
        }
    }

    private static HttpRequestMessage TokenRequest(string clientId, string secret, string channel = "CORE")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/v1/security/tokens")
        {
            Content = JsonContent.Create(new Dictionary<string, string> { ["client_id"] = clientId, ["client_secret"] = secret }),
        };
        request.Headers.Add("X-Correlation-ID", Guid.NewGuid().ToString());
        request.Headers.Add("X-Channel-ID", channel);
        return request;
    }

    private static TokenValidationParameters Validation(JsonWebKeySet jwks) => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = "sir-api",
        IssuerSigningKeys = jwks.GetSigningKeys(),
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
    };

    [Fact]
    public async Task Emite_un_JWT_RS256_valido_contra_el_JWKS_publicado()
    {
        var client = factory.CreateClient();

        var response = await client.SendAsync(TokenRequest(ClientId, ClientSecret));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = body.RootElement.GetProperty("data");
        Assert.Equal("Bearer", data.GetProperty("token_type").GetString());
        Assert.Contains("read:study-certificates", data.GetProperty("scope").GetString());

        var jwks = new JsonWebKeySet(await client.GetStringAsync("/.well-known/jwks.json"));
        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(data.GetProperty("access_token").GetString(), Validation(jwks));

        Assert.True(validation.IsValid, validation.Exception?.Message);
        Assert.Equal(ClientId, validation.Claims["sub"]);
        Assert.Equal("CORE", validation.Claims["channel"]);
    }

    [Fact]
    public async Task Secreto_incorrecto_responde_401_con_notifications()
    {
        var response = await factory.CreateClient().SendAsync(TokenRequest("cliente-inexistente", "incorrecto"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("E-PLT-0401", body.RootElement.GetProperty("notifications")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Canal_no_permitido_responde_400_con_notifications()
    {
        var response = await factory.CreateClient().SendAsync(TokenRequest(ClientId, ClientSecret, "OTRO"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("E-PLT-0001", body.RootElement.GetProperty("notifications")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Discovery_apunta_al_JWKS_del_emisor()
    {
        using var body = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/.well-known/openid-configuration"));

        Assert.Equal(Issuer, body.RootElement.GetProperty("issuer").GetString());
        Assert.Equal(Issuer + "/.well-known/jwks.json", body.RootElement.GetProperty("jwks_uri").GetString());
    }

    [Fact]
    public async Task Emisiones_concurrentes_mantienen_firmas_validas_y_jti_distintos()
    {
        using var client = factory.CreateClient();
        var jwks = new JsonWebKeySet(await client.GetStringAsync("/.well-known/jwks.json"));
        var tokens = await Task.WhenAll(Enumerable.Range(0, 24).Select(async _ =>
        {
            using var response = await client.SendAsync(TokenRequest(ClientId, ClientSecret));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var validation = await new JsonWebTokenHandler().ValidateTokenAsync(
                body.RootElement.GetProperty("data").GetProperty("access_token").GetString(), Validation(jwks));
            Assert.True(validation.IsValid, validation.Exception?.Message);
            return validation.Claims["jti"].ToString();
        }));
        Assert.Equal(24, tokens.Distinct().Count());
    }

    [Fact]
    public async Task Bloquea_al_cliente_despues_de_cinco_secretos_incorrectos()
    {
        // Host aislado: este caso no altera el estado de las otras pruebas.
        using var isolated = new Factory();
        using var client = isolated.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failed = await client.SendAsync(TokenRequest(ClientId, "secreto-incorrecto"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }
        using var locked = await client.SendAsync(TokenRequest(ClientId, ClientSecret));
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }
}
