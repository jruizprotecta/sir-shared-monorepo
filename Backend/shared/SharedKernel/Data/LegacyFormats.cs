using System.Globalization;

namespace SIR.SharedKernel.Data;

public static class LegacyFormats
{
    public const string LegacyDate = "yyyyMMdd";

    public const string LegacyTime = "HHmmss";

    public const string IsoDate = "yyyy-MM-dd";

    public const string Period = "yyyyMM";

    /// <summary>
    /// Convierte una fecha al formato heredado.
    /// </summary>
    /// <param name="date">Fecha opcional.</param>
    /// <returns>Texto yyyyMMdd o nulo.</returns>
    public static string? ToLegacyDate(DateOnly? date) => date?.ToString(LegacyDate, CultureInfo.InvariantCulture);

    /// <summary>
    /// Convierte una hora al formato heredado.
    /// </summary>
    /// <param name="time">Hora que se desea convertir.</param>
    /// <returns>Texto HHmmss.</returns>
    public static string ToLegacyTime(TimeOnly time) => time.ToString(LegacyTime, CultureInfo.InvariantCulture);

    /// <summary>
    /// Convierte '20240131' en '2024-01-31'. Si el texto no es una fecha válida, lo devuelve sin cambios.
    /// </summary>
    /// <param name="value">Fecha heredada.</param>
    /// <returns>Fecha ISO, el texto original o nulo.</returns>
    public static string? FromLegacyDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return TryParseLegacyDate(trimmed, out var date) ? date.ToString(IsoDate, CultureInfo.InvariantCulture) : trimmed;
    }

    /// <summary>
    /// Intenta interpretar una fecha heredada yyyyMMdd.
    /// </summary>
    /// <param name="value">Texto que se desea interpretar.</param>
    /// <param name="date">Fecha obtenida cuando el texto es válido.</param>
    /// <returns>Verdadero si el texto es una fecha válida.</returns>
    public static bool TryParseLegacyDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value?.Trim(), LegacyDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>
    /// Indica si el texto es un periodo yyyyMM válido.
    /// </summary>
    /// <param name="period">Periodo que se desea validar.</param>
    /// <returns>Verdadero si el periodo es válido.</returns>
    public static bool IsValidPeriod(string? period) =>
        period is { Length: 6 } && TryParseLegacyDate(period + "01", out _);
}
