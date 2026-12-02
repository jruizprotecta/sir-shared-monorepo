using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SIR.Certificaciones.Api;
using SIR.Certificaciones.Tests.Fakes;
using SIR.Data.Oracle;
using SIR.ServiceDefaults.Security;

namespace SIR.Certificaciones.Tests;

public class CertificacionesEndpointTests(CertificacionesEndpointTests.Factory factory)
    : IClassFixture<CertificacionesEndpointTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Execution:Mode", "Oracle");
            builder.UseSetting("ConnectionStrings:Oracle", "Data Source=test-oracle-unused;User Id=test;Password=test;");
            builder.UseSetting("Security:Enabled", "true");
            builder.UseSetting("Security:Authority", "http://127.0.0.1:6105");
            builder.UseSetting("Security:Audience", "sir-api");
            builder.UseSetting("Security:AuditUsers:sir-local-client", "SIRLOCAL");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOracleExecutor>();
                services.AddSingleton<IOracleExecutor, FakeOracleExecutor>();
                services.PostConfigure<HealthCheckServiceOptions>(options =>
                {
                    var existing = options.Registrations.FirstOrDefault(r => r.Name == "oracle");
                    if (existing is not null) options.Registrations.Remove(existing);
                    options.Registrations.Add(new HealthCheckRegistration(
                        "oracle",
                        _ => new HealthyCheck(),
                        failureStatus: null,
                        tags: ["ready"]));
                });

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

    private sealed class HealthyCheck : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(HealthCheckResult.Healthy());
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

            // Formato del token de prueba: "clientId|channel|scope1 scope2"
            var raw = header.ToString()["Bearer ".Length..].Trim();
            var parts = raw.Split('|');
            if (parts.Length != 3) return Task.FromResult(AuthenticateResult.Fail("Token de prueba inválido."));

            var claims = new List<Claim>
            {
                new("sub", parts[0]),
                new(SIRSecurity.ClientIdClaim, parts[0]),
                new(SIRSecurity.ChannelClaim, parts[1]),
                new(SIRSecurity.ScopeClaim, parts[2]),
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    private static HttpRequestMessage AuthorizedRequest(
        HttpMethod method,
        string path,
        string scopes = "read:study-certificates write:study-certificates",
        string channel = "CORE",
        string? userId = null,
        string? jsonBody = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", $"sir-local-client|{channel}|{scopes}");
        request.Headers.Add("X-Correlation-ID", Guid.NewGuid().ToString());
        request.Headers.Add("X-Channel-ID", channel);
        if (userId is not null) request.Headers.Add("X-User-ID", userId);
        if (jsonBody is not null) request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        return request;
    }

    [Fact]
    public async Task List_study_certificates_devuelve_coleccion_completa_en_snake_case()
    {
        var response = await factory.CreateClient().SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/1/beneficiaries/1/study-certificates"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        Assert.True(data.GetArrayLength() >= 1);
        Assert.Equal("0000000001", data[0].GetProperty("policy_number").GetString());
        Assert.Equal("INSTITUTO PRUEBA", data[0].GetProperty("institution_name").GetString());

        var pagination = doc.RootElement.GetProperty("meta").GetProperty("pagination");
        Assert.Equal(1, pagination.GetProperty("current_page").GetInt32());
        Assert.Equal(data.GetArrayLength(), pagination.GetProperty("items_per_page").GetInt32());
        Assert.Equal(data.GetArrayLength(), pagination.GetProperty("total_items").GetInt32());
    }

    [Fact]
    public async Task Check_existence_soporta_ambas_rutas_y_devuelve_404_si_no_existe()
    {
        var client = factory.CreateClient();

        var okMain = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/0000000001/beneficiaries/1/study-certificates/2026-01-01"));
        Assert.Equal(HttpStatusCode.OK, okMain.StatusCode);
        using (var doc = JsonDocument.Parse(await okMain.Content.ReadAsStringAsync()))
            Assert.True(doc.RootElement.GetProperty("data").GetProperty("exists").GetBoolean());

        var okAlias = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/0000000001/beneficiaries/1/study-certificates/2026-01-01/existence-checks"));
        Assert.Equal(HttpStatusCode.OK, okAlias.StatusCode);

        var notFound = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/0000000001/beneficiaries/1/study-certificates/2024-01-01"));
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        using (var doc = JsonDocument.Parse(await notFound.Content.ReadAsStringAsync()))
            Assert.Equal("E-CER-0404", doc.RootElement.GetProperty("notifications")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task List_certificate_reports_y_adult_students_devuelven_200_con_envelope()
    {
        var client = factory.CreateClient();

        var reportsResp = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/1/beneficiaries/1/certificate-reports"));
        Assert.Equal(HttpStatusCode.OK, reportsResp.StatusCode);
        using (var doc = JsonDocument.Parse(await reportsResp.Content.ReadAsStringAsync()))
        {
            var item = doc.RootElement.GetProperty("data")[0];
            Assert.Equal("EST", item.GetProperty("type_code").GetString());
            Assert.Equal("S", item.GetProperty("recalculation_indicator").GetString());
            Assert.Equal("2026-01-01", item.GetProperty("start_date").GetString());
            Assert.True(item.GetProperty("dni_check").GetBoolean());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("dju_check").ValueKind);
        }

        var adultsResp = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/beneficiaries/adult-students"));
        Assert.Equal(HttpStatusCode.OK, adultsResp.StatusCode);
        using (var doc = JsonDocument.Parse(await adultsResp.Content.ReadAsStringAsync()))
        {
            var item = doc.RootElement.GetProperty("data")[0];
            Assert.Equal("PERSONA PRUEBA UNITARIA", item.GetProperty("full_name").GetString());
            Assert.Equal("2006-01-01", item.GetProperty("birth_date").GetString());
        }
    }

    [Fact]
    public async Task Put_certificate_persiste_y_exige_scope_write_y_usuario_auditoria()
    {
        var client = factory.CreateClient();
        var body = JsonSerializer.Serialize(new
        {
            end_date = "2026-12-31",
            endorsement_number = 2,
            institution_name = "Pontificia Universidad Catolica",
            reception_date = "2026-06-02",
            effective_date = "2026-06-01",
            dni_check = true,
            dju_check = false,
            pes_check = true,
            bno_check = false,
            is_active = true,
            max_continuity_date = "2026-12-31",
        });

        // Sin X-User-ID -> 400
        var missingUser = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Put,
            "/v1/policies/1/beneficiaries/1/study-certificates/2026-06-01",
            jsonBody: body));
        Assert.Equal(HttpStatusCode.BadRequest, missingUser.StatusCode);

        // Con X-User-ID distinto al autorizado -> 403
        var wrongUser = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Put,
            "/v1/policies/1/beneficiaries/1/study-certificates/2026-06-01",
            userId: "OTROUSER",
            jsonBody: body));
        Assert.Equal(HttpStatusCode.Forbidden, wrongUser.StatusCode);

        // Con solo scope read -> 403
        var readOnly = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Put,
            "/v1/policies/1/beneficiaries/1/study-certificates/2026-06-01",
            scopes: "read:study-certificates",
            userId: "SIRLOCAL",
            jsonBody: body));
        Assert.Equal(HttpStatusCode.Forbidden, readOnly.StatusCode);

        // Comando válido -> 200 con institución normalizada
        var created = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Put,
            "/v1/policies/1/beneficiaries/1/study-certificates/2026-06-01",
            userId: "SIRLOCAL",
            jsonBody: body));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using (var doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync()))
        {
            var data = doc.RootElement.GetProperty("data");
            Assert.Equal("0000000001", data.GetProperty("policy_number").GetString());
            Assert.Equal("PONTIFICIA UNIVERSIDAD CATOLICA", data.GetProperty("institution_name").GetString());
            Assert.Equal("2026-06-01", data.GetProperty("start_date").GetString());
        }

        // Verificar existencia recién persistida
        var exists = await client.SendAsync(
            AuthorizedRequest(HttpMethod.Get, "/v1/policies/1/beneficiaries/1/study-certificates/2026-06-01"));
        Assert.Equal(HttpStatusCode.OK, exists.StatusCode);
    }

    [Fact]
    public async Task Contrato_estricto_rechaza_propiedad_desconocida_en_put()
    {
        var invalidBody = """
            {
              "end_date": "2026-12-31",
              "endorsement_number": 1,
              "institution_name": "UNI",
              "reception_date": "2026-01-02",
              "effective_date": "2026-01-01",
              "dni_check": true,
              "dju_check": false,
              "pes_check": false,
              "bno_check": false,
              "is_active": true,
              "max_continuity_date": "2026-12-31",
              "extra_no_permitido": 123
            }
            """;

        var response = await factory.CreateClient().SendAsync(AuthorizedRequest(
            HttpMethod.Put,
            "/v1/policies/1/beneficiaries/1/study-certificates/2026-03-01",
            userId: "SIRLOCAL",
            jsonBody: invalidBody));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_y_health_responden_200_y_contratos_estrictos_rechazan_query_no_permitido_y_fecha_invalida()
    {
        var client = factory.CreateClient();

        // /openapi/v1.json debe generarse sin errores con las 6 rutas
        var openApiResp = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApiResp.StatusCode);
        using (var doc = JsonDocument.Parse(await openApiResp.Content.ReadAsStringAsync()))
        {
            var paths = doc.RootElement.GetProperty("paths");
            Assert.True(paths.TryGetProperty("/v1/policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates", out _));
            Assert.True(paths.TryGetProperty("/v1/policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/{start_date}", out _));
            Assert.True(paths.TryGetProperty("/v1/policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/{start_date}/existence-checks", out _));
            Assert.True(paths.TryGetProperty("/v1/policies/{policy_number}/beneficiaries/{beneficiary_order}/certificate-reports", out _));
            Assert.True(paths.TryGetProperty("/v1/beneficiaries/adult-students", out _));
        }

        // Health checks
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        // Paginación rechazada porque el origen aún no pagina (AllowPagination = false)
        var extraQueryItem = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Get,
            "/v1/policies/0000000001/beneficiaries/1/study-certificates/2026-01-01?page_number=1"));
        Assert.Equal(HttpStatusCode.BadRequest, extraQueryItem.StatusCode);

        var extraQueryList = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Get,
            "/v1/policies/0000000001/beneficiaries/1/study-certificates?page_number=1"));
        Assert.Equal(HttpStatusCode.BadRequest, extraQueryList.StatusCode);

        // Fecha no ISO en ruta -> 400
        var invalidDate = await client.SendAsync(AuthorizedRequest(
            HttpMethod.Get,
            "/v1/policies/0000000001/beneficiaries/1/study-certificates/20260101"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);
    }
}
