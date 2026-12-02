using Microsoft.AspNetCore.Mvc;
using SIR.Api.Common;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api.Contracts.Requests;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Application.Commands;
using SIR.Certificaciones.Application.Queries;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Context;

namespace SIR.Certificaciones.Api.Controllers;

[StrictContract(AllowPagination = false)]
[Route("v1")]
public sealed class CertificacionesController(
    IRequestDispatcher dispatcher,
    IRequestContext requestContext) : ApiControllerBase
{

    /// <summary>
    /// Lista todos los certificados de estudios de la póliza y del beneficiario indicados.
    /// </summary>
    /// <param name="request">Parámetros de ruta enlazados y validados por ASP.NET Core.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Colección de certificados en una única página con metadatos y enlaces.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates", Name = "listStudyCertificates")]
    [OperationSecurity("read:study-certificates")]
    [ProducesResponseType<ListEnvelope<StudyCertificateResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListStudyCertificatesAsync(
        [FromRoute] ListStudyCertificatesRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync(
            new ListStudyCertificatesQuery(request.PolicyNumber, request.BeneficiaryOrder),
            cancellationToken);
        return Match(result, certificates => OkList(
            certificates.Select(ContractMappings.ToResponse).ToList()));
    }

    /// <summary>
    /// Consulta si existe el certificado de estudios identificado por los parámetros de ruta.
    /// </summary>
    /// <param name="request">Póliza, orden del beneficiario y fecha de inicio del certificado.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Indicador de existencia o notificación 404 cuando no existe el certificado.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/{start_date}",
        Name = "getStudyCertificate")]
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/{start_date}/existence-checks",
        Name = "checkStudyCertificateExistence")]
    [OperationSecurity("read:study-certificates")]
    [ProducesResponseType<ItemEnvelope<CertificateExistsResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<NotificationEnvelope>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStudyCertificateAsync(
        [FromRoute] GetStudyCertificateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync(
            new CheckStudyCertificateExistenceQuery(request.PolicyNumber, request.BeneficiaryOrder, request.StartDate),
            cancellationToken);
        return Match(result, existence => OkItem(ContractMappings.ToResponse(existence)));
    }

    /// <summary>
    /// Devuelve todos los antecedentes del beneficiario usados para elaborar el reporte de certificados.
    /// </summary>
    /// <param name="request">Póliza y orden del beneficiario.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Colección de antecedentes en una única página con metadatos y enlaces.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/certificate-reports", Name = "listCertificateReports")]
    [OperationSecurity("read:study-certificates")]
    [ProducesResponseType<ListEnvelope<CertificateReportResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCertificateReportsAsync(
        [FromRoute] ListCertificateReportsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync(
            new ListCertificateReportsQuery(request.PolicyNumber, request.BeneficiaryOrder),
            cancellationToken);
        return Match(result, reports => OkList(
            reports.Select(ContractMappings.ToResponse).ToList()));
    }

    /// <summary>
    /// Registra o reemplaza un certificado de estudios usando el usuario técnico de auditoría del contexto autenticado.
    /// </summary>
    /// <param name="route">Clave de ruta: póliza, orden del beneficiario y fecha de inicio.</param>
    /// <param name="body">Datos del certificado de estudios.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Certificado persistido leído en la misma transacción.</returns>
    [HttpPut("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/{start_date}",
        Name = "createOrReplaceStudyCertificate")]
    [OperationSecurity("write:study-certificates", isCommand: true)]
    [ProducesResponseType<ItemEnvelope<StudyCertificateResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<NotificationEnvelope>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<NotificationEnvelope>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateOrReplaceStudyCertificateAsync(
        [FromRoute] GetStudyCertificateRequest route,
        [FromBody] CreateOrReplaceStudyCertificateRequest body,
        CancellationToken cancellationToken)
    {
        var command = new CreateOrReplaceStudyCertificateCommand(
            route.PolicyNumber,
            route.BeneficiaryOrder,
            route.StartDate,
            body.EndDate,
            body.EndorsementNumber,
            body.InstitutionName,
            body.ReceptionDate,
            body.EffectiveDate,
            body.DniCheck,
            body.DjuCheck,
            body.PesCheck,
            body.BnoCheck,
            body.IsActive,
            body.MaxContinuityDate,
            requestContext.UserId);

        var result = await dispatcher.SendAsync(command, cancellationToken);
        return Match(result, certificate => OkItem(ContractMappings.ToResponse(certificate)));
    }

    /// <summary>
    /// Devuelve todos los beneficiarios mayores de 18 años con estudios registrados.
    /// </summary>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Colección de beneficiarios adultos estudiantes en una única página con metadatos y enlaces.</returns>
    [HttpGet("beneficiaries/adult-students", Name = "listAdultStudentBeneficiaries")]
    [OperationSecurity("read:study-certificates")]
    [ProducesResponseType<ListEnvelope<AdultStudentBeneficiaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAdultStudentBeneficiariesAsync(
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync(
            new ListAdultStudentBeneficiariesQuery(),
            cancellationToken);
        return Match(result, beneficiaries => OkList(
            beneficiaries.Select(ContractMappings.ToResponse).ToList()));
    }
}
