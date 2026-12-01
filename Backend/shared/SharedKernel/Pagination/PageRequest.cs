namespace SIR.SharedKernel.Pagination;

public sealed record PageRequest
{
    public const int DefaultLimit = 50;

    public const int MaxLimit = 200;

    /// <summary>
    /// Normaliza la página y el límite solicitados.
    /// </summary>
    /// <param name="pageNumber">Número de página desde 1; se usa 1 si no es positivo.</param>
    /// <param name="limitRecords">Registros por página; se acota a <see cref="MaxLimit"/>.</param>
    public PageRequest(int? pageNumber, int? limitRecords)
    {
        PageNumber = pageNumber is > 0 ? pageNumber.Value : 1;
        LimitRecords = limitRecords is > 0 ? Math.Min(limitRecords.Value, MaxLimit) : DefaultLimit;
    }

    public int PageNumber { get; }

    public int LimitRecords { get; }

    public static PageRequest Default { get; } = new(1, DefaultLimit);
}

public sealed record PagedList<T>(IReadOnlyList<T> Items, int PageNumber, int LimitRecords, int TotalRecords)
{
    public int TotalPages => LimitRecords == 0 ? 0 : (int)Math.Ceiling(TotalRecords / (double)LimitRecords);

    /// <summary>
    /// Pagina en memoria. Solo para orígenes que no paginan; cuando el origen admita desplazamiento y límite,
    /// la paginación debe hacerse en la base de datos.
    /// </summary>
    /// <param name="all">Colección completa.</param>
    /// <param name="page">Página solicitada.</param>
    /// <returns>Página con los elementos seleccionados y el total.</returns>
    public static PagedList<T> FromAll(IReadOnlyList<T> all, PageRequest page)
    {
        var offset = (long)(page.PageNumber - 1) * page.LimitRecords;
        var items = offset >= all.Count ? [] : all.Skip((int)offset).Take(page.LimitRecords).ToList();
        return new PagedList<T>(items, page.PageNumber, page.LimitRecords, all.Count);
    }
}
