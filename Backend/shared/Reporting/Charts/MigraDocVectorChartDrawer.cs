using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Charts;

public static class MigraDocVectorChartDrawer
{
    private static readonly XColor[] Palette =
    [
        XColor.FromArgb(31, 56, 100),
        XColor.FromArgb(46, 117, 182),
        XColor.FromArgb(56, 87, 35),
        XColor.FromArgb(197, 90, 17),
        XColor.FromArgb(112, 48, 160),
        XColor.FromArgb(47, 85, 151),
        XColor.FromArgb(84, 130, 53),
        XColor.FromArgb(191, 144, 0),
    ];

    /// <summary>
    /// Dibuja una página o bloque de gráfico de barras 100% vectorial directamente en el documento PDFsharp
    /// usando XGraphics (sin rasterización PNG ni dependencias nativas).
    /// </summary>
    /// <param name="document">Documento PDFsharp ya renderizado por MigraDoc.</param>
    /// <param name="chart">Datos calculados del gráfico.</param>
    /// <param name="orientation">Orientación de la página del reporte.</param>
    /// <param name="fontFamily">Familia tipográfica resuelta.</param>
    public static void AppendVectorChartPage(
        PdfDocument document,
        ComputedChart chart,
        ReportOrientation orientation,
        string fontFamily)
    {
        if (chart.Bars.Count == 0) return;

        var page = document.AddPage();
        page.Size = PdfSharp.PageSize.A4;
        page.Orientation = orientation == ReportOrientation.Landscape
            ? PdfSharp.PageOrientation.Landscape
            : PdfSharp.PageOrientation.Portrait;

        using var gfx = XGraphics.FromPdfPage(page);
        var margin = 42.0;
        var cardWidth = page.Width.Point - (margin * 2);
        var rowHeight = 24.0;
        var rowGap = 10.0;
        var cardHeight = 86.0 + chart.Bars.Count * (rowHeight + rowGap);

        var cardRect = new XRect(margin, margin + 20, cardWidth, cardHeight);
        gfx.DrawRoundedRectangle(new XPen(XColor.FromArgb(203, 213, 225), 1), new XSolidBrush(XColor.FromArgb(248, 250, 252)), cardRect, new XSize(8, 8));

        var titleFont = new XFont(fontFamily, 12, XFontStyleEx.Bold);
        var subtitleFont = new XFont(fontFamily, 9, XFontStyleEx.Regular);
        var labelFont = new XFont(fontFamily, 9, XFontStyleEx.Regular);
        var valueFont = new XFont(fontFamily, 9, XFontStyleEx.Bold);

        gfx.DrawString(chart.Title, titleFont, new XSolidBrush(XColor.FromArgb(31, 56, 100)),
            new XPoint(cardRect.Left + 18, cardRect.Top + 26));

        if (!string.IsNullOrWhiteSpace(chart.Subtitle))
        {
            gfx.DrawString(chart.Subtitle, subtitleFont, new XSolidBrush(XColor.FromArgb(71, 85, 105)),
                new XPoint(cardRect.Left + 18, cardRect.Top + 42));
        }

        var maxVal = chart.Bars.Max(b => Math.Abs(b.Value));
        if (maxVal <= 0m) maxVal = 1m;

        var labelArea = 135.0;
        var valueArea = 110.0;
        var barArea = Math.Max(120.0, cardWidth - labelArea - valueArea - 44.0);
        var barStartX = cardRect.Left + 18 + labelArea;
        var startY = cardRect.Top + 62;

        for (var i = 0; i < chart.Bars.Count; i++)
        {
            var bar = chart.Bars[i];
            var y = startY + i * (rowHeight + rowGap);
            var ratio = (double)(Math.Abs(bar.Value) / maxVal);
            var width = Math.Max(4.0, barArea * ratio);
            var color = Palette[i % Palette.Length];

            var labelText = bar.Label.Length <= 22 ? bar.Label : bar.Label[..21] + "…";
            gfx.DrawString(labelText, labelFont, XBrushes.Black,
                new XRect(cardRect.Left + 12, y, labelArea - 8, rowHeight), XStringFormats.CenterRight);

            gfx.DrawRectangle(new XSolidBrush(XColor.FromArgb(226, 232, 240)),
                new XRect(barStartX, y + 3, barArea, rowHeight - 6));

            gfx.DrawRectangle(new XSolidBrush(color),
                new XRect(barStartX, y + 3, width, rowHeight - 6));

            gfx.DrawString(bar.FormattedValue, valueFont, new XSolidBrush(XColor.FromArgb(15, 23, 42)),
                new XRect(barStartX + barArea + 8, y, valueArea, rowHeight), XStringFormats.CenterLeft);
        }

        var footerFont = new XFont(fontFamily, 8, XFontStyleEx.Regular);
        gfx.DrawString("Gráfico resumen vectorial generado en proceso por SIR.Reporting (PDFsharp XGraphics)",
            footerFont, new XSolidBrush(XColor.FromArgb(100, 116, 139)),
            new XPoint(margin, page.Height.Point - 28));
    }
}
