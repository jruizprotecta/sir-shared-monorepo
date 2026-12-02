using Microsoft.AspNetCore.Mvc;
using SIR.Api.Common;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api.Contracts.Requests;
using SIR.Certificaciones.Api.Contracts.Responses;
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
    public async Task<IActionResult> ListAsync(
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
    /// Genera el reporte oficial en PDF (o vista previa HTML) de los certificados de estudios del beneficiario.
    /// </summary>
    /// <param name="request">Parámetros de ruta validados.</param>
    /// <param name="format">Formato de salida: pdf (por defecto) o html.</param>
    /// <param name="engine">Motor de renderizado opcional: migradoc (por defecto) o gotenberg.</param>
    /// <param name="cancellationToken">Señal de cancelación HTTP.</param>
    /// <returns>Archivo PDF binario o vista previa HTML imprimible.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/report",
        Name = "downloadStudyCertificatesReport")]
    [OperationSecurity("read:study-certificates")]
    [Produces("application/pdf", "text/html", "application/json")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/html")]
    public async Task<IActionResult> DownloadReportAsync(
        [FromRoute] ListStudyCertificatesRequest request,
        [FromQuery(Name = "format")] string? format,
        [FromQuery(Name = "engine")] string? engine,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync(
            new GenerateStudyCertificatesReportQuery(
                request.PolicyNumber,
                request.BeneficiaryOrder,
                format ?? "pdf",
                engine,
                requestContext.CorrelationId),
            cancellationToken);

        return Match(result, file =>
        {
            Response.Headers["X-Report-Engine"] = file.EngineUsed;
            Response.Headers["X-Report-Duration-Ms"] = file.DurationMs.ToString();
            Response.Headers["X-Report-Sha256"] = file.Sha256;
            return File(file.Content, file.ContentType, file.FileName);
        });
    }
}
