using System.Globalization;
using System.Net;
using System.Text;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Charts;

public static class SeacsaSvgChartBuilder
{
    private static readonly string[] Palette =
    [
        "#1F3864", "#2E75B6", "#385723", "#C55A11", "#7030A0", "#2F5597", "#548235", "#BF9000",
    ];

    /// <summary>
    /// Genera un gráfico de barras horizontales 100% vectorial en formato SVG inline sin dependencias externas.
    /// </summary>
    /// <param name="chart">Serie calculada del gráfico.</param>
    /// <param name="width">Ancho del lienzo SVG en píxeles.</param>
    /// <returns>Cadena SVG lista para incrustarse en HTML5 / Scriban / Gotenberg.</returns>
    public static string BuildHorizontalBarSvg(ComputedChart chart, int width = 760)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (chart.Bars.Count == 0) return string.Empty;

        const int leftLabelWidth = 150;
        const int rightValueWidth = 135;
        const int barHeight = 22;
        const int rowGap = 10;
        const int headerHeight = 46;
        const int footerPadding = 16;

        var barAreaWidth = Math.Max(160, width - leftLabelWidth - rightValueWidth - 24);
        var height = headerHeight + chart.Bars.Count * (barHeight + rowGap) + footerPadding;
        var maxValue = chart.Bars.Max(b => Math.Abs(b.Value));
        if (maxValue <= 0m) maxValue = 1m;

        var sb = new StringBuilder(1024);
        sb.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"100%\" role=\"img\" aria-label=\"{WebUtility.HtmlEncode(chart.Title)}\">");
        sb.Append(CultureInfo.InvariantCulture,
            $"<rect x=\"0\" y=\"0\" width=\"{width}\" height=\"{height}\" rx=\"6\" fill=\"#F8FAFC\" stroke=\"#CBD5E1\" stroke-width=\"1\"/>");
        sb.Append(CultureInfo.InvariantCulture,
            $"<text x=\"16\" y=\"24\" font-family=\"Arial, sans-serif\" font-size=\"13\" font-weight=\"bold\" fill=\"#1F3864\">{WebUtility.HtmlEncode(chart.Title)}</text>");

        if (!string.IsNullOrWhiteSpace(chart.Subtitle))
        {
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"16\" y=\"39\" font-family=\"Arial, sans-serif\" font-size=\"10\" fill=\"#475569\">{WebUtility.HtmlEncode(chart.Subtitle)}</text>");
        }

        for (var i = 0; i < chart.Bars.Count; i++)
        {
            var bar = chart.Bars[i];
            var y = headerHeight + i * (barHeight + rowGap);
            var ratio = (double)(Math.Abs(bar.Value) / maxValue);
            var w = Math.Max(4.0, Math.Round(barAreaWidth * ratio, 1));
            var color = Palette[i % Palette.Length];

            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{leftLabelWidth - 8}\" y=\"{y + 15}\" text-anchor=\"end\" font-family=\"Arial, sans-serif\" font-size=\"11\" fill=\"#1E293B\">{WebUtility.HtmlEncode(Truncate(bar.Label, 20))}</text>");
            sb.Append(CultureInfo.InvariantCulture,
                $"<rect x=\"{leftLabelWidth}\" y=\"{y}\" width=\"{barAreaWidth}\" height=\"{barHeight}\" rx=\"3\" fill=\"#E2E8F0\"/>");
            sb.Append(CultureInfo.InvariantCulture,
                $"<rect x=\"{leftLabelWidth}\" y=\"{y}\" width=\"{w:0.#}\" height=\"{barHeight}\" rx=\"3\" fill=\"{color}\"/>");
            sb.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{leftLabelWidth + barAreaWidth + 8}\" y=\"{y + 15}\" font-family=\"Arial, sans-serif\" font-size=\"10.5\" font-weight=\"bold\" fill=\"#0F172A\">{WebUtility.HtmlEncode(bar.FormattedValue)}</text>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    /// <summary>
    /// Recorta etiquetas largas para evitar superposiciones visuales en el gráfico.
    /// </summary>
    /// <param name="text">Texto original.</param>
    /// <param name="maxLength">Longitud máxima permitida.</param>
    /// <returns>Texto recortado si excede el límite.</returns>
    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..(maxLength - 1)] + "…";
}
