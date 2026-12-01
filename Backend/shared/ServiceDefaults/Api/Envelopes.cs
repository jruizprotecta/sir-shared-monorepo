namespace SIR.ServiceDefaults.Api;

// Contrato común: el recurso viaja en "data"; las colecciones agregan "meta.pagination" y "links".
// Sin "success" ni "code" en el cuerpo. Los nombres JSON salen en snake_case por la política global.

public sealed record ItemEnvelope<T>(T Data);

public sealed record ListEnvelope<T>(IReadOnlyList<T> Data, ListMeta Meta, ListLinks Links);

public sealed record ListMeta(Pagination Pagination);

public sealed record Pagination(int CurrentPage, int ItemsPerPage, int TotalItems, int TotalPages);

public sealed record ListLinks(string Self, string? Next = null, string? Previous = null);

public sealed record NotificationEnvelope(IReadOnlyList<Notification> Notifications)
{
    public const int MaxItems = 10;
}

public sealed record Notification(
    string Category,
    string Code,
    string Message,
    string Action,
    DateTimeOffset Timestamp,
    string Uuid,
    string Severity);
