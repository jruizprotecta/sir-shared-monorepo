using Microsoft.AspNetCore.Mvc;
using SIR.Api.Common;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api.Contracts.Requests;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Application.Queries;
using SIR.Certificaciones.Domain;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Security;
using SIR.SharedKernel.Pagination;

namespace SIR.Certificaciones.Api.Controllers;

[StrictContract]
[Route("v1")]
public sealed class CertificacionesController(
    IQueryHandler<ListStudyCertificatesQuery, IReadOnlyList<StudyCertificate>> listHandler) : ApiControllerBase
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
}
