using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SIR.ServiceDefaults.Errors;
using SIR.SharedKernel.Pagination;
using SIR.SharedKernel.Results;

namespace SIR.ServiceDefaults.Api;

[ApiController]
[Produces("application/json")]
[ProducesResponseType<NotificationEnvelope>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<NotificationEnvelope>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<NotificationEnvelope>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<NotificationEnvelope>(StatusCodes.Status500InternalServerError)]
[ProducesResponseType<NotificationEnvelope>(StatusCodes.Status503ServiceUnavailable)]
public abstract class ApiControllerBase : ControllerBase
{

    /// <summary>
    /// Responde 200 con <c>{ data }</c>.
    /// </summary>
    /// <typeparam name="T">Tipo del recurso.</typeparam>
    /// <param name="data">Recurso devuelto.</param>
    /// <returns>Respuesta HTTP 200.</returns>
    protected IActionResult OkItem<T>(T data) => Ok(new ItemEnvelope<T>(data));

    /// <summary>
    /// Responde 200 con <c>{ data[], meta.pagination, links }</c> para una colección que el origen no pagina.
    /// </summary>
    /// <typeparam name="T">Tipo de los elementos.</typeparam>
    /// <param name="items">Colección completa.</param>
    /// <returns>Respuesta HTTP 200 con una única página.</returns>
    protected IActionResult OkList<T>(IReadOnlyList<T> items) =>
        OkPage(new PagedList<T>(items, 1, items.Count, items.Count));

    /// <summary>
    /// Responde 200 con <c>{ data[], meta.pagination, links }</c>.
    /// </summary>
    /// <typeparam name="T">Tipo de los elementos.</typeparam>
    /// <param name="page">Página de resultados.</param>
    /// <returns>Respuesta HTTP 200 con metadatos y enlaces de navegación.</returns>
    protected IActionResult OkPage<T>(PagedList<T> page) => Ok(new ListEnvelope<T>(
        page.Items,
        new ListMeta(new Pagination(page.PageNumber, page.LimitRecords, page.TotalRecords, page.TotalPages)),
        new ListLinks(
            Link(page.PageNumber, page.LimitRecords),
            page.PageNumber < page.TotalPages ? Link(page.PageNumber + 1, page.LimitRecords) : null,
            page.PageNumber > 1 ? Link(page.PageNumber - 1, page.LimitRecords) : null)));

    /// <summary>
    /// Responde 201 con el header Location y <c>{ data }</c>.
    /// </summary>
    /// <typeparam name="T">Tipo del recurso creado.</typeparam>
    /// <param name="location">URL del recurso creado.</param>
    /// <param name="data">Recurso creado.</param>
    /// <returns>Respuesta HTTP 201.</returns>
    protected IActionResult CreatedItem<T>(string location, T data) => Created(location, new ItemEnvelope<T>(data));

    /// <summary>
    /// Traduce un error esperado a 400, 401, 403, 404, 409, 422 o 500 con notificaciones.
    /// </summary>
    /// <param name="error">Error controlado del caso de uso.</param>
    /// <returns>Respuesta HTTP con el sobre de notificaciones.</returns>
    protected IActionResult ErrorResult(Error error) =>
        new ObjectResult(NotificationFactory.Envelope(HttpContext, error))
        {
            StatusCode = NotificationFactory.StatusCodeFor(error.Type),
        };

    /// <summary>
    /// Ejecuta <paramref name="onSuccess"/> cuando el resultado es exitoso o devuelve el error en caso contrario.
    /// </summary>
    /// <typeparam name="T">Tipo del valor del resultado.</typeparam>
    /// <param name="result">Resultado del caso de uso.</param>
    /// <param name="onSuccess">Respuesta para el valor obtenido.</param>
    /// <returns>Respuesta HTTP correspondiente.</returns>
    protected IActionResult Match<T>(Result<T> result, Func<T, IActionResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : ErrorResult(result.Error);

    /// <summary>
    /// Responde 204 cuando un comando sin valor es exitoso o devuelve el error en caso contrario.
    /// </summary>
    /// <param name="result">Resultado del comando.</param>
    /// <returns>Respuesta HTTP 204 o de error.</returns>
    protected IActionResult MatchNoContent(Result result) =>
        result.IsSuccess ? NoContent() : ErrorResult(result.Error);

    /// <summary>
    /// Construye el enlace de una página conservando los demás parámetros de consulta.
    /// </summary>
    /// <param name="pageNumber">Número de página del enlace.</param>
    /// <param name="limitRecords">Registros por página.</param>
    /// <returns>Ruta relativa con la consulta actualizada.</returns>
    private string Link(int pageNumber, int limitRecords)
    {
        var values = Request.Query
            .Where(item => item.Key is not ("page_number" or "limit_records"))
            .SelectMany(item => item.Value.Select(value => new KeyValuePair<string, string?>(item.Key, value)))
            .ToList();
        values.Add(new("page_number", pageNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        values.Add(new("limit_records", limitRecords.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return $"{Request.PathBase}{Request.Path}{QueryString.Create(values)}";
    }
}
