using Microsoft.AspNetCore.Mvc;
using SIR.Api.Common;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api.Contracts.Requests;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Application.Ports;
using SIR.Certificaciones.Application.Queries;
using SIR.Certificaciones.Domain;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Http;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Pagination;

namespace SIR.Certificaciones.Api.Controllers;

[StrictContract]
[Route("v1")]
public sealed class CertificacionesController(
    IQueryHandler<ListStudyCertificatesQuery, IReadOnlyList<StudyCertificate>> listHandler,
    IQueryHandler<GenerateStudyCertificatesReportQuery, StudyCertificatesReportFile> reportHandler) : ApiControllerBase
{

    /// <summary>
    /// Lista, paginados, los certificados de estudios de la póliza y del beneficiario indicados.
    /// </summary>
    /// <param name="request">Parámetros de ruta enlazados y validados por ASP.NET Core.</param>
    /// <param name="pageNumber">Página solicitada desde 1; por defecto 1.</param>
    /// <param name="limitRecords">Registros por página; por defecto 50, máximo 200.</param>
    /// <param name="cancellationToken">Señal de cancelación de la solicitud HTTP.</param>
    /// <returns>Página de certificados con metadatos y enlaces de navegación.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates", Name = "listStudyCertificates")]
    [OperationSecurity("read:study-certificates")]
    [ProducesResponseType<ListEnvelope<StudyCertificateResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync([FromRoute] ListStudyCertificatesRequest request,
        [FromQuery(Name = "page_number")] int? pageNumber, [FromQuery(Name = "limit_records")] int? limitRecords,
        CancellationToken cancellationToken)
    {
        var result = await listHandler.HandleAsync(
            new ListStudyCertificatesQuery(request.PolicyNumber, request.BeneficiaryOrder), cancellationToken);
        return Match(result, certificates => OkPage(PagedList<StudyCertificateResponse>.FromAll(
            certificates.Select(ContractMappings.ToResponse).ToList(), new PageRequest(pageNumber, limitRecords))));
    }

    /// <summary>
    /// Genera el reporte oficial en PDF (o vista previa HTML) de los certificados de estudios del beneficiario.
    /// </summary>
    /// <param name="request">Parámetros de ruta validados.</param>
    /// <param name="format">Formato de salida: pdf (por defecto) o html.</param>
    /// <param name="engine">Motor de renderizado opcional: migradoc (por defecto) o gotenberg.</param>
    /// <param name="cancellationToken">Señal de cancelación HTTP.</param>
    /// <returns>Archivo PDF binario o vista previa HTML imprimible.</returns>
    [HttpGet("policies/{policy_number}/beneficiaries/{beneficiary_order}/study-certificates/report", Name = "downloadStudyCertificatesReport")]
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
        var correlationId = CorrelationId.Get(HttpContext);
        var result = await reportHandler.HandleAsync(
            new GenerateStudyCertificatesReportQuery(
                request.PolicyNumber,
                request.BeneficiaryOrder,
                format ?? "pdf",
                engine,
                correlationId),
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
