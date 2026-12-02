using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Application;
using SIR.Certificaciones.Application.Commands;
using SIR.Certificaciones.Application.Queries;
using SIR.Certificaciones.Domain;
using SIR.Certificaciones.Infrastructure;
using SIR.Certificaciones.Infrastructure.Adapters.Oracle;
using SIR.Certificaciones.Tests.Fakes;
using SIR.Data.Oracle;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Tests;

public class DomainAndHandlersTests
{
    private static ServiceProvider CreateTestServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Execution:Mode"] = "Oracle",
                ["ConnectionStrings:Oracle"] = "Data Source=test-oracle-unused;User Id=test;Password=test;",
                ["Oracle:SuccessCode"] = "0",
                ["Oracle:Schemas:RentasApp"] = "PRORV_USERAPP",
                ["Oracle:Packages:StudyCertificates:SchemaKey"] = "RentasApp",
                ["Oracle:Packages:StudyCertificates:Name"] = "PKG_API_CERTIFICADO_EST",
                ["Oracle:CursorDateFormats:listCertificateReports:FEC_INICER:0"] = "dd/MM/yyyy",
                ["Oracle:CursorDateFormats:listCertificateReports:FEC_TERCER:0"] = "dd/MM/yyyy",
                ["Oracle:CursorDateFormats:listCertificateReports:FEC_RECCIA:0"] = "dd/MM/yyyy",
                ["Oracle:CursorDateFormats:listCertificateReports:FEC_INGCIA:0"] = "dd/MM/yyyy",
                ["Oracle:CursorDateFormats:listCertificateReports:FEC_EFECTO:0"] = "dd/MM/yyyy",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCertificacionesApplication();
        services.AddCertificacionesInfrastructure(configuration);
        services.RemoveAll<IOracleExecutor>();
        services.AddSingleton<IOracleExecutor, FakeOracleExecutor>();
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("1", "0000000001")]
    [InlineData("0000000001", "0000000001")]
    [InlineData("1234567890", "1234567890")]
    public void PolicyNumber_normaliza_con_ceros_a_diez_digitos(string raw, string expected)
    {
        var result = PolicyNumber.Create(raw);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("POL-001")]
    [InlineData("12345678901")]
    public void PolicyNumber_rechaza_valores_invalidos_sin_excepciones(string raw)
    {
        var result = PolicyNumber.Create(raw);

        Assert.True(result.IsFailure);
        Assert.Equal("E-CER-0001", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void StudyCertificateDraft_normaliza_institucion_y_valida_vigencia_y_utf8()
    {
        var ok = StudyCertificateDraft.Create(
            "1",
            1,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            1,
            "  universidad nacional  ",
            new DateOnly(2026, 1, 5),
            new DateOnly(2026, 1, 1),
            true,
            false,
            true,
            false,
            true,
            new DateOnly(2026, 12, 31),
            "SIRLOCAL");

        Assert.True(ok.IsSuccess);
        Assert.Equal("0000000001", ok.Value.Policy.Value);
        Assert.Equal("UNIVERSIDAD NACIONAL", ok.Value.InstitutionName);

        var invalidEnd = StudyCertificateDraft.Create(
            "1",
            1,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 5, 1),
            1,
            "UNI",
            new DateOnly(2026, 1, 5),
            new DateOnly(2026, 1, 1),
            true,
            false,
            false,
            false,
            true,
            new DateOnly(2026, 12, 31),
            "SIRLOCAL");
        Assert.True(invalidEnd.IsFailure);
        Assert.Equal("E-CER-0004", invalidEnd.Error.Code);

        // 26 caracteres 'Ñ' ocupan 52 bytes UTF-8 (> 50 bytes) aunque tengan <= 50 chars.
        var invalidUtf8 = StudyCertificateDraft.Create(
            "1",
            1,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            1,
            new string('Ñ', 26),
            new DateOnly(2026, 1, 5),
            new DateOnly(2026, 1, 1),
            true,
            false,
            false,
            false,
            true,
            new DateOnly(2026, 12, 31),
            "SIRLOCAL");
        Assert.True(invalidUtf8.IsFailure);
        Assert.Equal("E-CER-0006", invalidUtf8.Error.Code);
    }

    [Fact]
    public async Task Handlers_CQRS_resuelven_las_cinco_operaciones_con_ejecutor_Oracle()
    {
        await using var provider = CreateTestServices();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var listHandler = sp.GetRequiredService<IQueryHandler<ListStudyCertificatesQuery, IReadOnlyList<StudyCertificate>>>();
        var existsHandler = sp.GetRequiredService<IQueryHandler<CheckStudyCertificateExistenceQuery, CertificateExistence>>();
        var reportsHandler = sp.GetRequiredService<IQueryHandler<ListCertificateReportsQuery, IReadOnlyList<CertificateReportRecord>>>();
        var upsertHandler = sp.GetRequiredService<ICommandHandler<CreateOrReplaceStudyCertificateCommand, StudyCertificate>>();
        var adultHandler = sp.GetRequiredService<IQueryHandler<ListAdultStudentBeneficiariesQuery, IReadOnlyList<AdultStudentBeneficiary>>>();

        var listed = await listHandler.HandleAsync(new ListStudyCertificatesQuery("1", 1), CancellationToken.None);
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value);
        Assert.Equal("INSTITUTO PRUEBA", listed.Value[0].InstitutionName);

        var existsOk = await existsHandler.HandleAsync(
            new CheckStudyCertificateExistenceQuery("1", 1, new DateOnly(2026, 1, 1)),
            CancellationToken.None);
        Assert.True(existsOk.IsSuccess);
        Assert.True(existsOk.Value.Exists);

        var existsMissing = await existsHandler.HandleAsync(
            new CheckStudyCertificateExistenceQuery("1", 1, new DateOnly(2025, 1, 1)),
            CancellationToken.None);
        Assert.True(existsMissing.IsFailure);
        Assert.Equal(ErrorType.NotFound, existsMissing.Error.Type);
        Assert.Equal("E-CER-0404", existsMissing.Error.Code);

        var reports = await reportsHandler.HandleAsync(new ListCertificateReportsQuery("1", 1), CancellationToken.None);
        Assert.True(reports.IsSuccess);
        Assert.Single(reports.Value);
        Assert.Equal("EST", reports.Value[0].TypeCode);

        var upserted = await upsertHandler.HandleAsync(
            new CreateOrReplaceStudyCertificateCommand(
                "1",
                1,
                new DateOnly(2026, 7, 1),
                new DateOnly(2026, 12, 31),
                2,
                "Universidad de Lima",
                new DateOnly(2026, 7, 2),
                new DateOnly(2026, 7, 1),
                true,
                true,
                false,
                false,
                true,
                new DateOnly(2026, 12, 31),
                "SIRLOCAL"),
            CancellationToken.None);
        Assert.True(upserted.IsSuccess);
        Assert.Equal("UNIVERSIDAD DE LIMA", upserted.Value.InstitutionName);
        Assert.Equal(new DateOnly(2026, 7, 1), upserted.Value.StartDate);

        var adults = await adultHandler.HandleAsync(new ListAdultStudentBeneficiariesQuery(), CancellationToken.None);
        Assert.True(adults.IsSuccess);
        Assert.Single(adults.Value);
        Assert.Equal("PERSONA PRUEBA UNITARIA", adults.Value[0].FullName);

        // Verificar también el despacho mediante IRequestDispatcher registrado por AddSIRHandlers
        var dispatcher = sp.GetRequiredService<IRequestDispatcher>();
        var dispatchedList = await dispatcher.QueryAsync(new ListStudyCertificatesQuery("1", 1), CancellationToken.None);
        Assert.True(dispatchedList.IsSuccess);
        Assert.Equal(2, dispatchedList.Value.Count);
    }

    [Fact]
    public void Modo_Demo_es_rechazado_en_certificaciones()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Execution:Mode"] = "Demo",
                ["Oracle:Schemas:RentasApp"] = "PRORV_USERAPP",
                ["Oracle:Packages:StudyCertificates:SchemaKey"] = "RentasApp",
                ["Oracle:Packages:StudyCertificates:Name"] = "PKG_API_CERTIFICADO_EST",
            })
            .Build();

        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() =>
            services.AddCertificacionesInfrastructure(configuration));
    }

    [Fact]
    public async Task Modo_Oracle_ejecuta_directo_sin_requerir_ConfirmedOperations()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Execution:Mode"] = "Oracle",
                ["Oracle:SuccessCode"] = "0",
                ["Oracle:Schemas:RentasApp"] = "PRORV_USERAPP",
                ["Oracle:Packages:StudyCertificates:SchemaKey"] = "RentasApp",
                ["Oracle:Packages:StudyCertificates:Name"] = "PKG_API_CERTIFICADO_EST",
            })
            .Build();

        var options = new RepositoryOptions(configuration);
        var catalog = OraclePackageCatalog.Load(configuration, new OraclePackageKey("StudyCertificates"));
        var oracle = new Mock<IOracleExecutor>();
        oracle
            .Setup(x => x.ExecuteAsync(It.IsAny<OracleCallSpec>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OracleResult(
                new Dictionary<string, object?> { ["p_onnumerror"] = 0m, ["p_ovmsjerror"] = null },
                new Dictionary<string, IReadOnlyList<OracleRow>> { ["p_occursor"] = [] }));

        var repo = new CertificacionesRepository(
            oracle.Object,
            catalog,
            options,
            NullLogger<CertificacionesRepository>.Instance);

        var policy = PolicyNumber.Create("1").Value;
        var result = await repo.ListAsync(policy, 1, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Repositorio_traduce_codigo_de_package_y_revierte_transaccion_si_falla_relectura()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Execution:Mode"] = "Oracle",
                ["Oracle:SuccessCode"] = "0",
                ["Oracle:Errors:createOrReplaceStudyCertificate:6:Status"] = "422",
                ["Oracle:Errors:createOrReplaceStudyCertificate:6:Code"] = "E-CER-SP6",
                ["Oracle:Errors:createOrReplaceStudyCertificate:6:Message"] = "Vigencia duplicada en Oracle.",
                ["Oracle:Schemas:RentasApp"] = "PRORV_USERAPP",
                ["Oracle:Packages:StudyCertificates:SchemaKey"] = "RentasApp",
                ["Oracle:Packages:StudyCertificates:Name"] = "PKG_API_CERTIFICADO_EST",
            })
            .Build();

        var options = new RepositoryOptions(configuration);
        var catalog = OraclePackageCatalog.Load(configuration, new OraclePackageKey("StudyCertificates"));

        var draft = StudyCertificateDraft.Create(
            "1",
            1,
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 12, 31),
            1,
            "UNI",
            new DateOnly(2026, 8, 2),
            new DateOnly(2026, 8, 1),
            true,
            false,
            false,
            false,
            true,
            new DateOnly(2026, 12, 31),
            "SIRLOCAL").Value;

        // 1) Código de negocio 6 -> 422 E-CER-SP6 y rollback de la sesión
        var rolledBackOnError = false;
        var oracleError = new Mock<IOracleExecutor>();
        oracleError
            .Setup(x => x.ExecuteAsync(It.IsAny<OracleCallSpec>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OracleResult(
                new Dictionary<string, object?> { ["p_onnumerror"] = 6m, ["p_ovmsjerror"] = "ORA-detalle" },
                new Dictionary<string, IReadOnlyList<OracleRow>>()));
        oracleError
            .Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new DelegatingOracleSession(oracleError.Object, () => rolledBackOnError = true));

        var repoError = new CertificacionesRepository(
            oracleError.Object, catalog, options, NullLogger<CertificacionesRepository>.Instance);
        var spErrorResult = await repoError.UpsertAsync(draft, CancellationToken.None);

        Assert.True(spErrorResult.IsFailure);
        Assert.Equal(ErrorType.BusinessRule, spErrorResult.Error.Type);
        Assert.Equal("E-CER-SP6", spErrorResult.Error.Code);
        Assert.True(rolledBackOnError);

        // 2) Upsert OK pero relectura devuelve 0 filas -> E-CER-0501 y rollback de la sesión
        var rolledBackOnReadAfterWrite = false;
        var oracleEmptyRead = new Mock<IOracleExecutor>();
        oracleEmptyRead
            .Setup(x => x.ExecuteAsync(It.IsAny<OracleCallSpec>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((OracleCallSpec call, CancellationToken _) =>
                call.Name.EndsWith("sp_lst_cert_estudio", StringComparison.OrdinalIgnoreCase)
                    ? new OracleResult(
                        new Dictionary<string, object?> { ["p_onnumerror"] = 0m, ["p_ovmsjerror"] = null },
                        new Dictionary<string, IReadOnlyList<OracleRow>> { ["p_occursor"] = [] })
                    : new OracleResult(
                        new Dictionary<string, object?> { ["p_onnumerror"] = 0m, ["p_ovmsjerror"] = null },
                        new Dictionary<string, IReadOnlyList<OracleRow>>()));
        oracleEmptyRead
            .Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new DelegatingOracleSession(oracleEmptyRead.Object, () => rolledBackOnReadAfterWrite = true));

        var repoEmptyRead = new CertificacionesRepository(
            oracleEmptyRead.Object, catalog, options, NullLogger<CertificacionesRepository>.Instance);
        var readAfterWriteResult = await repoEmptyRead.UpsertAsync(draft, CancellationToken.None);

        Assert.True(readAfterWriteResult.IsFailure);
        Assert.Equal(ErrorType.Failure, readAfterWriteResult.Error.Type);
        Assert.Equal("E-CER-0501", readAfterWriteResult.Error.Code);
        Assert.True(rolledBackOnReadAfterWrite);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("S", true)]
    [InlineData("s", true)]
    [InlineData("N", false)]
    [InlineData("n", false)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void CursorMapping_Flag_acepta_indicadores_numericos_y_SN(string? raw, bool? expected)
    {
        var row = new OracleRow(new Dictionary<string, object?> { ["IND_DNI"] = raw });

        Assert.Equal(expected, CursorMapping.Flag(row, "IND_DNI"));
    }

    [Fact]
    public void CursorMapping_Flag_rechaza_indicador_desconocido()
    {
        var row = new OracleRow(new Dictionary<string, object?> { ["IND_DNI"] = "X" });

        Assert.Throws<InvalidDataException>(() => CursorMapping.Flag(row, "IND_DNI"));
    }
}
