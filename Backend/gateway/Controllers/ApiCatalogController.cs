using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SIR.ServiceDefaults.Hosting;
using SIR.ServiceDefaults.Http;

namespace SIR.Gateway.Controllers;

[ApiController]
[AllowAnonymous]
[SkipStandardHeaders]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class ApiCatalogController(IHostEnvironment environment, IOptions<SIROptions> options) : ControllerBase
{

    /// <summary>
    /// Devuelve el contrato público agregado de las APIs o 404 cuando la referencia está deshabilitada.
    /// </summary>
    /// <returns>Documento JSON incluido en la compilación y publicación del Gateway, o 404.</returns>
    [HttpGet("/openapi/v1.json")]
    public IActionResult Get()
    {
        if (environment.IsProduction() || !(options.Value.EnableApiReference ?? environment.IsDevelopment()))
            return NotFound();

        return PhysicalFile(Path.Combine(AppContext.BaseDirectory, "catalog", "openapi.json"), "application/json");
    }
}
