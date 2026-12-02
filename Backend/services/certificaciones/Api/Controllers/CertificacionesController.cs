using Microsoft.AspNetCore.Mvc;
using SIR.Api.Common;
using SIR.Application.Common.Messaging;
using SIR.Certificaciones.Api.Contracts.Requests;
using SIR.Certificaciones.Api.Contracts.Responses;
using SIR.Certificaciones.Application.Queries;
using SIR.ServiceDefaults.Api;
using SIR.ServiceDefaults.Security;

namespace SIR.Certificaciones.Api.Controllers;

[StrictContract(AllowPagination = false)]
[Route("v1")]
public sealed class CertificacionesController(IRequestDispatcher dispatcher) : ApiControllerBase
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
}
