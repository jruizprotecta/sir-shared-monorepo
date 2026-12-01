namespace SIR.SharedKernel.Time;

public static class LimaTime
{
    private static readonly TimeZoneInfo Zone = Resolve();

    /// <summary>
    /// Obtiene la hora local de Lima a partir del reloj indicado.
    /// </summary>
    /// <param name="timeProvider">Reloj del proceso.</param>
    /// <returns>Fecha y hora local de Lima.</returns>
    public static DateTime Now(TimeProvider timeProvider) =>
        TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, Zone);

    /// <summary>
    /// Resuelve la zona horaria con su identificador IANA o de Windows, o crea una zona fija UTC-5.
    /// </summary>
    /// <returns>Zona horaria de Lima.</returns>
    private static TimeZoneInfo Resolve()
    {
        foreach (var id in new[] { "America/Lima", "SA Pacific Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)) return zone;
        }
        return TimeZoneInfo.CreateCustomTimeZone("Lima", TimeSpan.FromHours(-5), "Lima", "Lima");
    }
}
