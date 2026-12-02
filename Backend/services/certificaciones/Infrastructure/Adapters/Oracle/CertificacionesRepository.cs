using System.Globalization;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Domain;
using SIR.Certificaciones.Infrastructure.Adapters.Oracle.Inputs;
using SIR.Data.Oracle;
using SIR.SharedKernel.Exceptions;
using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Infrastructure.Adapters.Oracle;

public sealed class CertificacionesRepository(
    IOracleExecutor oracle,
    OraclePackageCatalog packages,
    RepositoryOptions options,
    ILogger<CertificacionesRepository> logger) : IStudyCertificateRepository
{
    private const string Dependency = "Oracle";
    private const string OpListCertificates = "listStudyCertificates";
    private const string OpCheckExistence = "getStudyCertificate";
    private const string OpListReports = "listCertificateReports";
    private const string OpUpsertCertificate = "createOrReplaceStudyCertificate";
    private const string OpListAdultStudents = "listAdultStudentBeneficiaries";

    /// <summary>
    /// Consulta Oracle y materializa los certificados de estudios del beneficiario.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Colección de certificados o error controlado.</returns>
    public Task<Result<IReadOnlyList<StudyCertificate>>> ListAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        CancellationToken cancellationToken) =>
        ExecuteSafeAsync(
            OpListCertificates,
            async () =>
            {
                IReadOnlyList<StudyCertificate> items = await QueryStudyCertificatesAsync(
                    oracle,
                    policyNumber,
                    beneficiaryOrder,
                    cancellationToken);
                return Result.Success(items);
            });

    /// <summary>
    /// Comprueba la existencia del certificado por póliza, beneficiario y fecha de inicio.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="startDate">Fecha de inicio del certificado.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Indicador de existencia o error 404 cuando no existe el certificado.</returns>
    public Task<Result<CertificateExistence>> CheckExistenceAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        DateOnly startDate,
        CancellationToken cancellationToken) =>
        ExecuteSafeAsync<CertificateExistence>(
            OpCheckExistence,
            async () =>
            {
                var result = await StudyCertificateOracleCalls.CheckStudyCertificateExistence(
                    packages.Bind(oracle),
                    new CheckStudyCertificateExistenceInput
                    {
                        PolicyNumber = policyNumber.Value,
                        BeneficiaryOrder = beneficiaryOrder,
                        StartDate = startDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    },
                    options.MessageSize)
                    .ExecuteAsync(cancellationToken);

                result.EnsureSuccess(options.SuccessCode);
                if (result.Get<string?>("return_value") is null)
                    return CertificateErrors.CertificateNotFound;

                return Result.Success(new CertificateExistence(true));
            });

    /// <summary>
    /// Ejecuta la rutina de antecedentes de certificados y materializa las columnas del cursor.
    /// </summary>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Colección de antecedentes o error controlado.</returns>
    public Task<Result<IReadOnlyList<CertificateReportRecord>>> ListReportsAsync(
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        CancellationToken cancellationToken) =>
        ExecuteSafeAsync(
            OpListReports,
            async () =>
            {
                var result = await StudyCertificateOracleCalls.ListCertificateReports(
                    packages.Bind(oracle),
                    new ListCertificateReportsInput
                    {
                        PolicyNumber = policyNumber.Value,
                        BeneficiaryOrder = beneficiaryOrder,
                    },
                    options.MessageSize)
                    .ExecuteAsync(cancellationToken);

                result.EnsureSuccess(options.SuccessCode);
                IReadOnlyList<CertificateReportRecord> rows = result.Cursor("po_cursor").Select(row => new CertificateReportRecord
                {
                    PolicyNumber = row.Text("NUM_POLIZA"),
                    EndorsementNumber = row.Number("NUM_ENDOSO"),
                    BeneficiaryOrder = row.Number("NUM_ORDEN"),
                    TypeCode = row.Text("COD_TIPO"),
                    StartDate = CursorMapping.Date(row, "FEC_INICER", options, OpListReports),
                    EndDate = CursorMapping.Date(row, "FEC_TERCER", options, OpListReports),
                    ReceptionDate = CursorMapping.Date(row, "FEC_RECCIA", options, OpListReports),
                    EntryDate = CursorMapping.Date(row, "FEC_INGCIA", options, OpListReports),
                    EffectiveDate = CursorMapping.Date(row, "FEC_EFECTO", options, OpListReports),
                    InstitutionName = row.Text("GLS_NOMINSTITUCION"),
                    RecalculationIndicator = row.Text("COD_INDRELIQUIDAR"),
                    DniCheck = CursorMapping.Flag(row, "IND_DNI"),
                    DjuCheck = CursorMapping.Flag(row, "IND_DJU"),
                    PesCheck = CursorMapping.Flag(row, "IND_PES"),
                    BnoCheck = CursorMapping.Flag(row, "IND_BNO"),
                    IsActive = CursorMapping.Flag(row, "EST_ACT"),
                }).ToArray();

                return Result.Success(rows);
            });

    /// <summary>
    /// Guarda el certificado y relee el registro persistido dentro de la misma transacción antes de confirmar.
    /// </summary>
    /// <param name="draft">Datos validados del certificado y usuario técnico de auditoría.</param>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Certificado persistido o error controlado.</returns>
    public async Task<Result<StudyCertificate>> UpsertAsync(
        StudyCertificateDraft draft,
        CancellationToken cancellationToken)
    {
        var activeOperation = OpUpsertCertificate;
        try
        {
            await using var session = await oracle.BeginTransactionAsync(cancellationToken);
            var result = await StudyCertificateOracleCalls.CreateOrReplaceStudyCertificate(
                packages.Bind(session),
                new CreateOrReplaceStudyCertificateInput
                {
                    PolicyNumber = draft.Policy.Value,
                    BeneficiaryOrder = draft.BeneficiaryOrder,
                    StartDate = draft.StartDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    EndDate = draft.EndDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    EndorsementNumber = draft.EndorsementNumber,
                    InstitutionName = draft.InstitutionName,
                    ReceptionDate = draft.ReceptionDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    EffectiveDate = draft.EffectiveDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                    AuditUser = draft.AuditUser,
                    DniCheck = draft.DniCheck ? 1 : 0,
                    DjuCheck = draft.DjuCheck ? 1 : 0,
                    PesCheck = draft.PesCheck ? 1 : 0,
                    BnoCheck = draft.BnoCheck ? 1 : 0,
                    IsActive = draft.IsActive ? 1 : 0,
                    MaxContinuityDate = draft.MaxContinuityDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                },
                options.MessageSize)
                .ExecuteAsync(cancellationToken);

            result.EnsureSuccess(options.SuccessCode);

            // Relectura en la misma transacción antes de confirmar: nunca devolver el request como si fuera lo persistido.
            activeOperation = OpListCertificates;
            var saved = await QueryStudyCertificatesAsync(session, draft.Policy, draft.BeneficiaryOrder, cancellationToken);
            var matching = saved.Where(x => x.StartDate == draft.StartDate).ToArray();
            if (matching.Length != 1)
                return CertificateErrors.ReadAfterWriteFailed;

            await session.CommitAsync(cancellationToken);
            return Result.Success(matching[0]);
        }
        catch (OraclePackageException ex)
        {
            return HandlePackageError<StudyCertificate>(activeOperation, ex);
        }
        catch (OracleException ex)
        {
            throw new DependencyUnavailableException(
                Dependency,
                "No se pudo completar la operación en Oracle. Consulte antes de reintentar un comando.",
                ex);
        }
        catch (InvalidDataException ex)
        {
            logger.LogError(ex, "El cursor de {Operation} incumplió el contrato esperado.", activeOperation);
            return Error.Failure(ErrorCodes.InternalError);
        }
        catch (OverflowException ex)
        {
            logger.LogError(ex, "Un número de {Operation} excedió la precisión admitida por .NET.", activeOperation);
            return Error.Failure(ErrorCodes.InternalError);
        }
    }

    /// <summary>
    /// Ejecuta la rutina de beneficiarios adultos estudiantes y materializa su cursor.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación de la operación.</param>
    /// <returns>Colección de beneficiarios adultos estudiantes o error controlado.</returns>
    public Task<Result<IReadOnlyList<AdultStudentBeneficiary>>> ListAdultStudentBeneficiariesAsync(
        CancellationToken cancellationToken) =>
        ExecuteSafeAsync(
            OpListAdultStudents,
            async () =>
            {
                var result = await StudyCertificateOracleCalls.ListAdultStudentBeneficiaries(
                    packages.Bind(oracle),
                    new ListAdultStudentBeneficiariesInput(),
                    options.MessageSize)
                    .ExecuteAsync(cancellationToken);

                result.EnsureSuccess(options.SuccessCode);
                IReadOnlyList<AdultStudentBeneficiary> rows = result.Cursor("p_occursor").Select(row => new AdultStudentBeneficiary
                {
                    PolicyNumber = row.Text("NUM_POLIZA"),
                    PensionTypeCode = row.Text("COD_TIPPENSION"),
                    BeneficiaryOrder = row.Number("NUM_ORDEN"),
                    FullName = row.Text("NOMBEN"),
                    StartDate = CursorMapping.Date(row, "FEC_INICER", options, OpListAdultStudents),
                    EndDate = CursorMapping.Date(row, "FEC_TERCER", options, OpListAdultStudents),
                    BirthDate = CursorMapping.Date(row, "FEC_NACBEN", options, OpListAdultStudents),
                    Age = row.Text("EDAD"),
                    IsActive = CursorMapping.Flag(row, "EST_ACT"),
                    DniCheck = CursorMapping.Flag(row, "IND_DNI"),
                    DjuCheck = CursorMapping.Flag(row, "IND_DJU"),
                    PesCheck = CursorMapping.Flag(row, "IND_PES"),
                    BnoCheck = CursorMapping.Flag(row, "IND_BNO"),
                    TypeCode = row.Text("COD_TIPO"),
                }).ToArray();

                return Result.Success(rows);
            });

    /// <summary>
    /// Ejecuta la consulta de certificados sobre el ejecutor o sesión transaccional activos.
    /// </summary>
    /// <param name="target">Ejecutor Oracle o sesión transaccional.</param>
    /// <param name="policyNumber">Número de póliza normalizado.</param>
    /// <param name="beneficiaryOrder">Orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Arreglo materializado de certificados.</returns>
    private async Task<StudyCertificate[]> QueryStudyCertificatesAsync(
        IOracleExecutor target,
        PolicyNumber policyNumber,
        int beneficiaryOrder,
        CancellationToken cancellationToken)
    {
        var result = await StudyCertificateOracleCalls.ListStudyCertificates(
            packages.Bind(target),
            new ListStudyCertificatesInput
            {
                PolicyNumber = policyNumber.Value,
                BeneficiaryOrder = beneficiaryOrder,
            },
            options.MessageSize)
            .ExecuteAsync(cancellationToken);

        result.EnsureSuccess(options.SuccessCode);
        return result.Cursor("p_occursor").Select(row => new StudyCertificate
        {
            PolicyNumber = row.Text("NUM_POLIZA"),
            EndorsementNumber = row.Number("NUM_ENDOSO"),
            BeneficiaryOrder = row.Number("NUM_ORDEN"),
            StartDate = CursorMapping.Date(row, "FEC_INICER", options, OpListCertificates),
            EndDate = CursorMapping.Date(row, "FEC_TERCER", options, OpListCertificates),
            FrequencyCode = row.Text("COD_FRECUENCIA"),
            InstitutionName = row.Text("GLS_NOMINSTITUCION"),
            ReceptionDate = CursorMapping.Date(row, "FEC_RECCIA", options, OpListCertificates),
            EntryDate = CursorMapping.Date(row, "FEC_INGCIA", options, OpListCertificates),
            EffectiveDate = CursorMapping.Date(row, "FEC_EFECTO", options, OpListCertificates),
            DniCheck = CursorMapping.Flag(row, "IND_DNI"),
            DjuCheck = CursorMapping.Flag(row, "IND_DJU"),
            PesCheck = CursorMapping.Flag(row, "IND_PES"),
            BnoCheck = CursorMapping.Flag(row, "IND_BNO"),
            IsActive = CursorMapping.Flag(row, "EST_ACT"),
            MaxContinuityDate = CursorMapping.Date(row, "FEC_MAXCONT", options, OpListCertificates),
            LoadNumber = row.Number("NUM_CARGAS"),
        }).ToArray();
    }

    /// <summary>
    /// Centraliza la traducción de errores de package, contrato de cursor y conectividad Oracle.
    /// </summary>
    /// <typeparam name="T">Tipo del resultado esperado.</typeparam>
    /// <param name="operationId">Nombre de la operación ejecutada.</param>
    /// <param name="action">Acción asíncrona sobre Oracle.</param>
    /// <returns>Resultado exitoso o error controlado.</returns>
    private async Task<Result<T>> ExecuteSafeAsync<T>(string operationId, Func<Task<Result<T>>> action)
    {
        try
        {
            return await action();
        }
        catch (OraclePackageException ex)
        {
            return HandlePackageError<T>(operationId, ex);
        }
        catch (OracleException ex)
        {
            throw new DependencyUnavailableException(
                Dependency,
                "No se pudo completar la operación en Oracle. Consulte antes de reintentar un comando.",
                ex);
        }
        catch (InvalidDataException ex)
        {
            logger.LogError(ex, "El cursor de {Operation} incumplió el contrato esperado.", operationId);
            return Error.Failure(ErrorCodes.InternalError);
        }
        catch (OverflowException ex)
        {
            logger.LogError(ex, "Un número de {Operation} excedió la precisión admitida por .NET.", operationId);
            return Error.Failure(ErrorCodes.InternalError);
        }
    }

    /// <summary>
    /// Registra el código del package y lo traduce mediante RepositoryOptions sin exponer detalle técnico.
    /// </summary>
    /// <typeparam name="T">Tipo del resultado fallido.</typeparam>
    /// <param name="operationId">Nombre de la operación ejecutada.</param>
    /// <param name="exception">Excepción emitida por EnsureSuccess.</param>
    /// <returns>Resultado fallido con error público.</returns>
    private Result<T> HandlePackageError<T>(string operationId, OraclePackageException exception)
    {
        logger.LogWarning("Package {Operation} returned code {Code}", operationId, exception.ErrorCode);
        logger.LogDebug("Package technical detail: {Detail}", exception.TechnicalMessage);
        return options.Translate(operationId, exception.ErrorCode);
    }
}
