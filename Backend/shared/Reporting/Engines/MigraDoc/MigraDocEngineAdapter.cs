using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Assets;
using SIR.Reporting.Charts;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Engines.MigraDoc;

public sealed class MigraDocEngineAdapter(CorporateAssetCache assetCache, ReportingOptions options) : IPdfEngineAdapter
{
    public ReportEngineKind EngineKind => ReportEngineKind.MigraDoc;

    /// <summary>
    /// Renderiza el modelo calculado a PDF en memoria mediante PDFsharp / MigraDoc v6 (MIT $0),
    /// aplicando exactamente uno de los 4 temas visuales reales de Protecta / SEACSA
    /// (SeacsaClassic, ProtectaFormal, ProtectaLetter o SbsRegulatory).
    /// </summary>
    /// <param name="model">Modelo completo del reporte.</param>
    /// <param name="correlationId">Correlación HTTP incrustada en los metadatos del PDF.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>Bytes del PDF y tipo MIME application/pdf.</returns>
    public Task<(byte[] Content, string ContentType)> RenderAsync(
        ComputedReportModel model,
        string correlationId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CorporateFontResolver.EnsureRegistered(options.CustomFontsDirectory);

        var def = model.Definition;
        var fontFamily = ResolveFontFamily(def.Theme);

        var doc = new Document();
        doc.Info.Title = def.Title;
        doc.Info.Subject = $"{def.ReportCode}@{def.Version}";
        doc.Info.Author = "SIR.Reporting (.NET 10)";
        doc.Info.Keywords = $"report={def.ReportCode};version={def.Version};theme={def.Theme};engine=migradoc;correlation_id={correlationId}";

        ConfigureStyles(doc, fontFamily, def.Theme);

        var section = doc.AddSection();
        ConfigurePageSetup(section, def);

        // 1. Cabecera y pie repetidos según el tema real
        BuildHeader(section, model);
        BuildFooter(section, model);

        // 2. Bloques del cuerpo en orden componible
        BuildLetterHeader(section, model);
        BuildHeaderFields(section, model);
        BuildSectionBoxes(section, model.SectionBoxes, def);
        BuildParagraphs(section, model.BodyParagraphs, def.Theme);
        BuildSummaryCards(section, model);
        BuildDataTable(section, model);
        BuildSectionBoxes(section, model.PostTableSectionBoxes, def);
        BuildParagraphs(section, model.PostTableParagraphs, def.Theme);
        BuildSummaryItems(section, model);
        BuildFootnotes(section, model);
        BuildSignature(section, model);

        cancellationToken.ThrowIfCancellationRequested();

        var renderer = new PdfDocumentRenderer
        {
            Document = doc,
        };
        renderer.RenderDocument();

        var pdfDoc = renderer.PdfDocument;
        if (model.Chart is not null)
        {
            MigraDocVectorChartDrawer.AppendVectorChartPage(
                pdfDoc,
                model.Chart,
                def.Orientation,
                fontFamily);
        }

        if (!string.IsNullOrWhiteSpace(def.Watermark))
            ApplyWatermark(pdfDoc, def.Watermark, fontFamily);

        using var ms = new MemoryStream(64 * 1024);
        pdfDoc.Save(ms, false);
        return Task.FromResult((ms.ToArray(), "application/pdf"));
    }

    /// <summary>
    /// Determina la familia tipográfica fiel al modelo original (Serif para SEACSA/SBS, Sans para Protecta Formal/Cartas).
    /// </summary>
    /// <param name="theme">Tema visual del reporte.</param>
    /// <returns>Nombre de familia registrada en CorporateFontResolver.</returns>
    private static string ResolveFontFamily(ReportTheme theme) => theme switch
    {
        ReportTheme.ProtectaFormal or ReportTheme.ProtectaLetter => CorporateFontResolver.SansFamily,
        _ => CorporateFontResolver.SerifFamily,
    };

    /// <summary>
    /// Configura el estilo base del documento según el tema.
    /// </summary>
    /// <param name="document">Documento MigraDoc.</param>
    /// <param name="fontFamily">Familia tipográfica.</param>
    /// <param name="theme">Tema visual.</param>
    private static void ConfigureStyles(Document document, string fontFamily, ReportTheme theme)
    {
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = fontFamily;
        normal.Font.Size = theme == ReportTheme.SbsRegulatory ? 7.5 : 8.8;
        normal.Font.Color = Colors.Black;
    }

    /// <summary>
    /// Configura tamaño A4, orientación y márgenes fieles a los PDFs reales.
    /// </summary>
    /// <param name="section">Sección principal.</param>
    /// <param name="def">Definición declarativa.</param>
    private static void ConfigurePageSetup(Section section, ReportDefinition def)
    {
        var ps = section.PageSetup;
        ps.PageFormat = PageFormat.A4;
        ps.Orientation = def.Orientation == ReportOrientation.Landscape ? Orientation.Landscape : Orientation.Portrait;

        switch (def.Theme)
        {
            case ReportTheme.SeacsaClassic:
                ps.LeftMargin = Unit.FromCentimeter(1.1);
                ps.RightMargin = Unit.FromCentimeter(1.1);
                ps.TopMargin = Unit.FromCentimeter(2.9);
                ps.BottomMargin = Unit.FromCentimeter(1.8);
                ps.HeaderDistance = Unit.FromCentimeter(0.8);
                ps.FooterDistance = Unit.FromCentimeter(0.7);
                break;

            case ReportTheme.ProtectaFormal:
                ps.LeftMargin = Unit.FromCentimeter(1.5);
                ps.RightMargin = Unit.FromCentimeter(1.5);
                ps.TopMargin = Unit.FromCentimeter(3.1);
                ps.BottomMargin = Unit.FromCentimeter(1.6);
                ps.HeaderDistance = Unit.FromCentimeter(0.8);
                ps.FooterDistance = Unit.FromCentimeter(0.7);
                break;

            case ReportTheme.ProtectaLetter:
                ps.LeftMargin = Unit.FromCentimeter(2.0);
                ps.RightMargin = Unit.FromCentimeter(1.8);
                ps.TopMargin = Unit.FromCentimeter(2.4);
                ps.BottomMargin = Unit.FromCentimeter(1.8);
                ps.HeaderDistance = Unit.FromCentimeter(0.8);
                ps.FooterDistance = Unit.FromCentimeter(0.7);
                break;

            case ReportTheme.SbsRegulatory:
                ps.LeftMargin = Unit.FromCentimeter(0.9);
                ps.RightMargin = Unit.FromCentimeter(0.9);
                ps.TopMargin = Unit.FromCentimeter(1.8);
                ps.BottomMargin = Unit.FromCentimeter(1.1);
                ps.HeaderDistance = Unit.FromCentimeter(0.8);
                ps.FooterDistance = Unit.FromCentimeter(0.6);
                break;
        }
    }

    /// <summary>
    /// Construye la cabecera repetida según el tema real de Protecta / SEACSA.
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private void BuildHeader(Section section, ComputedReportModel model)
    {
        var def = model.Definition;
        var header = section.Headers.Primary;
        var widthCm = GetUsableWidthCm(def);
        var limaDate = model.GeneratedAtUtc.ToOffset(TimeSpan.FromHours(-5)).ToString("dd/MM/yyyy");

        switch (def.Theme)
        {
            case ReportTheme.SeacsaClassic:
            {
                var topTbl = header.AddTable();
                topTbl.AddColumn(Unit.FromCentimeter(widthCm * 0.72));
                topTbl.AddColumn(Unit.FromCentimeter(widthCm * 0.28));
                var r0 = topTbl.AddRow();

                var compP = r0.Cells[0].AddParagraph(def.CompanyName);
                compP.Format.Font.Italic = true;
                compP.Format.Font.Size = 9;
                var divP = r0.Cells[0].AddParagraph(def.DivisionName);
                divP.Format.Font.Italic = true;
                divP.Format.Font.Size = 8.5;

                var fechaP = r0.Cells[1].AddParagraph($"Fecha  :  {limaDate}");
                fechaP.Format.Alignment = ParagraphAlignment.Right;
                fechaP.Format.Font.Italic = true;
                fechaP.Format.Font.Size = 8.5;

                var pagP = r0.Cells[1].AddParagraph();
                pagP.Format.Alignment = ParagraphAlignment.Right;
                pagP.Format.Font.Italic = true;
                pagP.Format.Font.Size = 8.5;
                pagP.AddText("Pág.   :  ");
                pagP.AddPageField();
                pagP.AddText("/");
                pagP.AddNumPagesField();

                var titleP = header.AddParagraph(def.Title.ToUpperInvariant());
                titleP.Format.Alignment = ParagraphAlignment.Center;
                titleP.Format.Font.Bold = true;
                titleP.Format.Font.Underline = Underline.Single;
                titleP.Format.Font.Size = 10.5;
                titleP.Format.SpaceBefore = Unit.FromPoint(4);

                if (!string.IsNullOrWhiteSpace(def.Subtitle))
                {
                    var subP = header.AddParagraph(def.Subtitle.ToUpperInvariant());
                    subP.Format.Alignment = ParagraphAlignment.Center;
                    subP.Format.Font.Bold = true;
                    subP.Format.Font.Underline = Underline.Single;
                    subP.Format.Font.Size = 9.5;
                }
                break;
            }

            case ReportTheme.ProtectaFormal:
            {
                var logoName = string.IsNullOrWhiteSpace(def.HeaderImageAsset)
                    ? "Logo-Protecta-Security.png"
                    : def.HeaderImageAsset;
                var logoBytes = assetCache.GetImageBytes(logoName);
                if (logoBytes is { Length: > 0 })
                {
                    var imgP = header.AddParagraph();
                    imgP.Format.SpaceAfter = Unit.FromPoint(6);
                    var img = imgP.AddImage($"base64:{Convert.ToBase64String(logoBytes)}");
                    img.LockAspectRatio = true;
                    img.Width = Unit.FromCentimeter(5.2);
                }

                var titleP = header.AddParagraph(def.Title.ToUpperInvariant());
                titleP.Format.Alignment = ParagraphAlignment.Center;
                titleP.Format.Font.Bold = true;
                titleP.Format.Font.Size = 13;
                titleP.Format.SpaceAfter = Unit.FromPoint(4);
                break;
            }

            case ReportTheme.ProtectaLetter:
            {
                var logoName = string.IsNullOrWhiteSpace(def.HeaderImageAsset)
                    ? "Logo-Protecta-Security.png"
                    : def.HeaderImageAsset;
                var logoBytes = assetCache.GetImageBytes(logoName);
                if (logoBytes is { Length: > 0 })
                {
                    var imgP = header.AddParagraph();
                    imgP.Format.Alignment = ParagraphAlignment.Right;
                    var img = imgP.AddImage($"base64:{Convert.ToBase64String(logoBytes)}");
                    img.LockAspectRatio = true;
                    img.Width = Unit.FromCentimeter(5.2);
                }
                break;
            }

            case ReportTheme.SbsRegulatory:
            {
                var titleP = header.AddParagraph(def.Title.ToUpperInvariant());
                titleP.Format.Alignment = ParagraphAlignment.Left;
                titleP.Format.Font.Bold = true;
                titleP.Format.Font.Size = 9.5;
                titleP.Format.SpaceAfter = Unit.FromPoint(4);
                break;
            }
        }
    }

    /// <summary>
    /// Construye el pie de página fiel a los modelos reales (Sistema Previsional / Subsistema en SeacsaClassic).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private void BuildFooter(Section section, ComputedReportModel model)
    {
        var def = model.Definition;
        var footer = section.Footers.Primary;

        if (def.Theme == ReportTheme.SeacsaClassic)
        {
            var sysP = footer.AddParagraph(def.SystemName);
            sysP.Format.Font.Italic = true;
            sysP.Format.Font.Size = 8.5;

            var subP = footer.AddParagraph(def.SubsystemName);
            subP.Format.Font.Italic = true;
            subP.Format.Font.Size = 8.5;
        }

        var footerBytes = assetCache.GetImageBytes(def.FooterImageAsset);
        if (footerBytes is { Length: > 0 })
        {
            var imgP = footer.AddParagraph();
            imgP.Format.SpaceBefore = Unit.FromPoint(3);
            var img = imgP.AddImage($"base64:{Convert.ToBase64String(footerBytes)}");
            img.LockAspectRatio = true;
            img.Width = Unit.FromCentimeter(Math.Min(GetUsableWidthCm(def), 17.5));
        }
    }

    /// <summary>
    /// Dibuja la cabecera de carta formal (Fecha izquierda, sello URGENTE derecha, destinatario, atención y referencia).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildLetterHeader(Section section, ComputedReportModel model)
    {
        if (model.LetterHeader is not { } lh) return;

        var widthCm = GetUsableWidthCm(model.Definition);
        var tbl = section.AddTable();
        tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.65));
        tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.35));

        var row = tbl.AddRow();
        if (!string.IsNullOrWhiteSpace(lh.CityDate))
        {
            var pDate = row.Cells[0].AddParagraph(lh.CityDate);
            pDate.Format.Font.Size = 9.5;
            pDate.Format.SpaceAfter = Unit.FromPoint(10);
        }

        if (!string.IsNullOrWhiteSpace(lh.RightBadgeTitle))
        {
            var b1 = row.Cells[1].AddParagraph(lh.RightBadgeTitle);
            b1.Format.Alignment = ParagraphAlignment.Center;
            b1.Format.Font.Size = 18;
        }
        if (!string.IsNullOrWhiteSpace(lh.RightBadgeSubtitle))
        {
            var b2 = row.Cells[1].AddParagraph(lh.RightBadgeSubtitle);
            b2.Format.Alignment = ParagraphAlignment.Center;
            b2.Format.Font.Size = 9.5;
        }

        for (var i = 0; i < lh.AddresseeLines.Count; i++)
        {
            var p = section.AddParagraph(lh.AddresseeLines[i]);
            p.Format.Font.Size = 9.5;
            if (i <= 1) p.Format.Font.Bold = true;
            if (lh.AddresseeLines[i].StartsWith("Presente", StringComparison.OrdinalIgnoreCase))
                p.Format.Font.Underline = Underline.Single;
        }

        if (!string.IsNullOrWhiteSpace(lh.Attention))
        {
            var p = section.AddParagraph();
            p.Format.SpaceBefore = Unit.FromPoint(8);
            p.Format.Font.Size = 9.5;
            p.AddText("Atención:          ");
            p.AddText(lh.Attention);
        }

        if (!string.IsNullOrWhiteSpace(lh.Reference))
        {
            var p = section.AddParagraph();
            p.Format.SpaceBefore = Unit.FromPoint(6);
            p.Format.Font.Size = 9.5;
            var rLbl = p.AddFormattedText("Referencia:", TextFormat.Underline);
            p.AddText("        ");
            var rVal = p.AddFormattedText(lh.Reference, TextFormat.Bold);
            _ = rLbl;
            _ = rVal;
        }

        if (lh.ShowDashedDivider)
        {
            var div = section.AddParagraph();
            div.Format.SpaceBefore = Unit.FromPoint(4);
            div.Format.SpaceAfter = Unit.FromPoint(10);
            div.Format.Borders.Bottom.Style = BorderStyle.DashSmallGap;
            div.Format.Borders.Bottom.Width = 0.8;
            div.Format.Borders.Bottom.Color = Colors.Black;
        }
    }

    /// <summary>
    /// Dibuja los metadatos de cabecera sin cajas azules, fiel a los PDFs reales (lista vertical en SeacsaClassic
    /// o dos columnas sobre línea horizontal en ProtectaFormal).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildHeaderFields(Section section, ComputedReportModel model)
    {
        if (model.HeaderFields.Count == 0) return;

        var def = model.Definition;
        var widthCm = GetUsableWidthCm(def);

        if (def.Theme == ReportTheme.ProtectaFormal)
        {
            var leftFields = model.HeaderFields.Where(f => !f.RightSide).ToArray();
            var rightFields = model.HeaderFields.Where(f => f.RightSide).ToArray();
            if (rightFields.Length == 0 && leftFields.Length > 1)
            {
                var half = (leftFields.Length + 1) / 2;
                rightFields = leftFields[half..];
                leftFields = leftFields[..half];
            }

            var tbl = section.AddTable();
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.16));
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.34));
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.19));
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.31));

            var maxRows = Math.Max(leftFields.Length, rightFields.Length);
            for (var i = 0; i < maxRows; i++)
            {
                var r = tbl.AddRow();
                r.TopPadding = Unit.FromPoint(1.5);
                r.BottomPadding = Unit.FromPoint(1.5);
                if (i < leftFields.Length)
                {
                    r.Cells[0].AddParagraph(leftFields[i].Label).Format.Font.Bold = true;
                    r.Cells[1].AddParagraph($":  {leftFields[i].FormattedValue}").Format.Font.Bold = true;
                }
                if (i < rightFields.Length)
                {
                    r.Cells[2].AddParagraph(rightFields[i].Label).Format.Font.Bold = true;
                    r.Cells[3].AddParagraph($":  {rightFields[i].FormattedValue}").Format.Font.Bold = true;
                }
            }

            var line = section.AddParagraph();
            line.Format.Borders.Bottom.Width = 0.8;
            line.Format.Borders.Bottom.Color = Colors.Black;
            line.Format.SpaceAfter = Unit.FromPoint(8);
            return;
        }

        // Lista limpia "Etiqueta : Valor" (como Detalle/Resumen de Archivo Contable o Beneficiarios)
        var listTbl = section.AddTable();
        listTbl.AddColumn(Unit.FromCentimeter(3.6));
        listTbl.AddColumn(Unit.FromCentimeter(0.4));
        listTbl.AddColumn(Unit.FromCentimeter(widthCm - 4.0));

        foreach (var field in model.HeaderFields)
        {
            var r = listTbl.AddRow();
            r.TopPadding = Unit.FromPoint(1);
            r.BottomPadding = Unit.FromPoint(1);
            var lp = r.Cells[0].AddParagraph(field.Label);
            lp.Format.Font.Bold = true;
            lp.Format.Font.Size = 8.5;

            var cp = r.Cells[1].AddParagraph(":");
            cp.Format.Font.Size = 8.5;

            var vp = r.Cells[2].AddParagraph(field.FormattedValue);
            vp.Format.Font.Size = 8.5;
        }

        var sp = section.AddParagraph();
        sp.Format.SpaceAfter = Unit.FromPoint(5);
    }

    /// <summary>
    /// Dibuja las cajas de sección enmarcadas (usadas en Endosos PP_Rpt_EndDefEnHerencia y Fichas PP_Rpt_PensRegistroPagos).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="boxes">Secciones calculadas.</param>
    /// <param name="def">Definición del reporte.</param>
    private static void BuildSectionBoxes(
        Section section,
        IReadOnlyList<ComputedSectionBox> boxes,
        ReportDefinition def)
    {
        if (boxes.Count == 0) return;

        var widthCm = GetUsableWidthCm(def);
        foreach (var box in boxes)
        {
            if (!box.TitleInsideBorder && !string.IsNullOrWhiteSpace(box.Title))
            {
                var tp = section.AddParagraph(box.Title);
                tp.Format.Font.Bold = true;
                tp.Format.Font.Size = 9;
                tp.Format.SpaceBefore = Unit.FromPoint(6);
                tp.Format.SpaceAfter = Unit.FromPoint(2);
                tp.Format.KeepWithNext = true;
            }

            var tbl = section.AddTable();
            tbl.Borders.Width = 0;
            tbl.Borders.Color = Colors.Black;
            tbl.LeftPadding = Unit.FromPoint(6);
            tbl.RightPadding = Unit.FromPoint(6);

            if (box.SingleLineBanner && box.Fields.Count > 0)
            {
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.72));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.28));
                var r = tbl.AddRow();
                r.TopPadding = Unit.FromPoint(3);
                r.BottomPadding = Unit.FromPoint(3);
                r.Cells[0].AddParagraph(box.Fields[0].Label).Format.Font.Bold = true;
                var vp = r.Cells[1].AddParagraph(box.Fields[0].FormattedValue);
                vp.Format.Alignment = ParagraphAlignment.Right;
                vp.Format.Font.Bold = true;
            }
            else if (box.Columns == 2)
            {
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.16));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.42));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.18));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.24));

                if (box.TitleInsideBorder && !string.IsNullOrWhiteSpace(box.Title))
                {
                    var tr = tbl.AddRow();
                    tr.Cells[0].MergeRight = 3;
                    var tp = tr.Cells[0].AddParagraph(box.Title);
                    tp.Format.Font.Bold = true;
                    tp.Format.Font.Underline = Underline.Single;
                    tp.Format.Font.Size = 8.5;
                    tr.TopPadding = Unit.FromPoint(4);
                    tr.BottomPadding = Unit.FromPoint(3);
                }

                var left = box.Fields.Where(f => !f.RightSide).ToArray();
                var right = box.Fields.Where(f => f.RightSide).ToArray();
                if (right.Length == 0 && left.Length > 1)
                {
                    var half = (left.Length + 1) / 2;
                    right = left[half..];
                    left = left[..half];
                }

                var max = Math.Max(left.Length, right.Length);
                for (var i = 0; i < max; i++)
                {
                    var r = tbl.AddRow();
                    r.TopPadding = Unit.FromPoint(2);
                    r.BottomPadding = Unit.FromPoint(2);
                    if (i < left.Length)
                    {
                        r.Cells[0].AddParagraph(left[i].Label).Format.Font.Size = 8.2;
                        r.Cells[1].AddParagraph($":  {left[i].FormattedValue}").Format.Font.Size = 8.2;
                    }
                    if (i < right.Length)
                    {
                        r.Cells[2].AddParagraph(right[i].Label).Format.Font.Size = 8.2;
                        r.Cells[3].AddParagraph($":  {right[i].FormattedValue}").Format.Font.Size = 8.2;
                    }
                }
            }
            else
            {
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.30));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.04));
                tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.66));

                if (box.TitleInsideBorder && !string.IsNullOrWhiteSpace(box.Title))
                {
                    var tr = tbl.AddRow();
                    tr.Cells[0].MergeRight = 2;
                    var tp = tr.Cells[0].AddParagraph(box.Title);
                    tp.Format.Font.Bold = true;
                    tp.Format.Font.Underline = Underline.Single;
                    tp.Format.Font.Size = 8.5;
                    tr.TopPadding = Unit.FromPoint(4);
                    tr.BottomPadding = Unit.FromPoint(3);
                }

                foreach (var f in box.Fields)
                {
                    var r = tbl.AddRow();
                    r.TopPadding = Unit.FromPoint(1.8);
                    r.BottomPadding = Unit.FromPoint(1.8);
                    r.Cells[0].AddParagraph(f.Label).Format.Font.Size = 8.2;
                    r.Cells[1].AddParagraph(":").Format.Font.Size = 8.2;
                    r.Cells[2].AddParagraph(f.FormattedValue).Format.Font.Size = 8.2;
                }
            }

            // Dibujar únicamente el marco exterior del recuadro (sin cuadrícula interior), fiel a los .rpt reales.
            if (tbl.Rows.Count > 0 && tbl.Columns.Count > 0)
            {
                var lastRow = tbl.Rows.Count - 1;
                var lastCol = tbl.Columns.Count - 1;
                for (var rIdx = 0; rIdx <= lastRow; rIdx++)
                {
                    var row = tbl.Rows[rIdx];
                    row.Cells[0].Borders.Left.Width = 0.75;
                    row.Cells[lastCol].Borders.Right.Width = 0.75;
                    if (rIdx == 0) row.Borders.Top.Width = 0.75;
                    if (rIdx == lastRow) row.Borders.Bottom.Width = 0.75;
                }
            }

            var sp = section.AddParagraph();
            sp.Format.SpaceAfter = Unit.FromPoint(6);
        }
    }

    /// <summary>
    /// Dibuja las tarjetas de resumen contable por grupo (como 1222.pdf y PP_Rpt_ContableResGtoSep).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildSummaryCards(Section section, ComputedReportModel model)
    {
        if (model.SummaryCards.Count == 0) return;

        var widthCm = GetUsableWidthCm(model.Definition);
        foreach (var card in model.SummaryCards)
        {
            foreach (var mf in card.MetaFields)
            {
                var mp = section.AddParagraph();
                mp.Format.Font.Size = 8.5;
                mp.Format.SpaceBefore = Unit.FromPoint(4);
                mp.AddFormattedText($"{mf.Label,-18}", TextFormat.Bold);
                mp.AddText($" :  {mf.FormattedValue}");
            }

            var tbl = section.AddTable();
            tbl.Borders.Top.Width = 0.75;
            tbl.Borders.Bottom.Width = 0.75;
            tbl.Borders.Left.Width = 0.75;
            tbl.Borders.Right.Width = 0.75;
            tbl.Borders.Color = Colors.Black;
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.5));
            tbl.AddColumn(Unit.FromCentimeter(widthCm * 0.5));

            var titleRow = tbl.AddRow();
            titleRow.Cells[0].MergeRight = 1;
            titleRow.TopPadding = Unit.FromPoint(3);
            titleRow.BottomPadding = Unit.FromPoint(3);
            titleRow.Borders.Bottom.Width = 0.5;
            var tp = titleRow.Cells[0].AddParagraph(card.CardTitle);
            tp.Format.Alignment = ParagraphAlignment.Center;
            tp.Format.Font.Bold = true;
            tp.Format.Font.Size = 9;

            var dataRow = tbl.AddRow();
            dataRow.TopPadding = Unit.FromPoint(8);
            dataRow.BottomPadding = Unit.FromPoint(8);
            dataRow.Cells[0].Borders.Right.Width = 0.75;

            var lp = dataRow.Cells[0].AddParagraph($"{card.LeftLabel}   :   {card.LeftValue}");
            lp.Format.Alignment = ParagraphAlignment.Center;
            lp.Format.Font.Size = 9;

            var rp = dataRow.Cells[1].AddParagraph($"{card.RightLabel}   :   {card.RightValue}");
            rp.Format.Alignment = ParagraphAlignment.Center;
            rp.Format.Font.Size = 9;

            var sp = section.AddParagraph();
            sp.Format.SpaceAfter = Unit.FromPoint(6);
        }
    }

    /// <summary>
    /// Agrega párrafos formales o legales interpolados.
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="paragraphs">Lista de párrafos.</param>
    /// <param name="theme">Tema visual.</param>
    private static void BuildParagraphs(Section section, IReadOnlyList<string> paragraphs, ReportTheme theme)
    {
        if (paragraphs.Count == 0) return;

        var size = theme == ReportTheme.ProtectaLetter ? 9.2 : 8.8;
        foreach (var text in paragraphs)
        {
            var isBoldHeading = text.StartsWith("**", StringComparison.Ordinal) && text.EndsWith("**", StringComparison.Ordinal) && text.Length > 4;
            var clean = isBoldHeading ? text[2..^2] : text;
            var p = section.AddParagraph(clean);
            p.Format.Font.Size = size;
            p.Format.Font.Bold = isBoldHeading;
            p.Format.Alignment = isBoldHeading ? ParagraphAlignment.Left : ParagraphAlignment.Justify;
            p.Format.SpaceAfter = Unit.FromPoint(isBoldHeading ? 2 : 6);
        }
    }

    /// <summary>
    /// Dibuja la tabla de datos con estética fiel en blanco y negro (bordes negros, encabezado repetido,
    /// doble fila de encabezado /2../16 para SBS, grupos, subtotales y totales).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildDataTable(Section section, ComputedReportModel model)
    {
        var def = model.Definition;
        var cols = def.Columns;
        if (cols.Count == 0) return;

        if (!string.IsNullOrWhiteSpace(def.TableTitle))
        {
            var tt = section.AddParagraph(def.TableTitle);
            tt.Format.Font.Bold = true;
            tt.Format.Font.Size = 9;
            tt.Format.SpaceBefore = Unit.FromPoint(4);
            tt.Format.SpaceAfter = Unit.FromPoint(4);
            tt.Format.KeepWithNext = true;
        }

        var fullWidthCm = GetUsableWidthCm(def);
        var ratio = def.TableWidthRatio is > 0.2 and <= 1.0 ? def.TableWidthRatio.Value : 1.0;
        var widthCm = fullWidthCm * ratio;
        var totalWeight = cols.Sum(c => c.WidthWeight > 0 ? c.WidthWeight : 1.0);
        var fontSize = def.Theme == ReportTheme.SbsRegulatory
            ? 6.4
            : cols.Count > 11 ? 6.5 : cols.Count > 8 ? 7.2 : 8.0;

        var table = section.AddTable();
        if (def.CenterTable && ratio < 0.99)
            table.Rows.LeftIndent = Unit.FromCentimeter((fullWidthCm - widthCm) / 2.0);

        table.Borders.Width = 0.5;
        table.Borders.Color = Colors.Black;
        table.Borders.Top.Width = 1.0;
        table.Borders.Bottom.Width = 1.0;
        table.Borders.Left.Width = 1.0;
        table.Borders.Right.Width = 1.0;
        table.LeftPadding = Unit.FromPoint(2.5);
        table.RightPadding = Unit.FromPoint(2.5);
        table.TopPadding = Unit.FromPoint(2.0);
        table.BottomPadding = Unit.FromPoint(2.0);

        foreach (var col in cols)
        {
            var w = (col.WidthWeight > 0 ? col.WidthWeight : 1.0) / totalWeight * widthCm;
            table.AddColumn(Unit.FromCentimeter(w));
        }

        var hasSubHeaders = cols.Any(c => !string.IsNullOrWhiteSpace(c.SubHeader));

        // Encabezado clásico B/N repetido en cada página
        var hdrRow = table.AddRow();
        hdrRow.HeadingFormat = true;
        hdrRow.Format.Font.Bold = true;
        hdrRow.Format.Font.Size = fontSize;
        hdrRow.VerticalAlignment = VerticalAlignment.Center;
        hdrRow.Borders.Bottom.Width = hasSubHeaders ? 0.0 : 1.0;

        for (var c = 0; c < cols.Count; c++)
        {
            var p = hdrRow.Cells[c].AddParagraph(cols[c].Label);
            p.Format.Alignment = ParagraphAlignment.Center;
        }

        if (hasSubHeaders)
        {
            var subRow = table.AddRow();
            subRow.HeadingFormat = true;
            subRow.Format.Font.Bold = true;
            subRow.Format.Font.Size = fontSize;
            subRow.Borders.Top.Width = 0.0;
            subRow.Borders.Bottom.Width = 1.0;
            for (var c = 0; c < cols.Count; c++)
            {
                var p = subRow.Cells[c].AddParagraph(cols[c].SubHeader ?? string.Empty);
                p.Format.Alignment = ParagraphAlignment.Center;
            }
        }

        foreach (var group in model.Groups)
        {
            if (!string.IsNullOrWhiteSpace(group.GroupTitle))
            {
                var grpRow = table.AddRow();
                grpRow.Cells[0].MergeRight = cols.Count - 1;
                grpRow.Borders.Top.Width = 0.8;
                grpRow.Borders.Bottom.Width = 0.6;
                var gp = grpRow.Cells[0].AddParagraph(group.GroupTitle);
                gp.Format.Font.Bold = true;
                gp.Format.Font.Size = fontSize + 0.3;
            }

            foreach (var dataRow in group.Rows)
            {
                var tr = table.AddRow();
                tr.VerticalAlignment = VerticalAlignment.Center;
                // En informes clásicos SEACSA las filas internas no llevan líneas horizontales pesadas (salvo SBS)
                if (def.Theme == ReportTheme.SeacsaClassic)
                {
                    tr.Borders.Top.Width = 0.0;
                    tr.Borders.Bottom.Width = 0.0;
                }

                for (var c = 0; c < cols.Count; c++)
                {
                    var p = tr.Cells[c].AddParagraph(dataRow.Cells[c]);
                    p.Format.Font.Size = fontSize;
                    p.Format.Alignment = MapAlignment(cols[c].Alignment);
                }
            }

            if (group.SubtotalCells is not null)
                AppendTotalRow(table, cols, group.SubtotalCells, fontSize, isGrandTotal: false);
        }

        if (model.TotalRows == 0)
        {
            var emptyRow = table.AddRow();
            emptyRow.Cells[0].MergeRight = cols.Count - 1;
            var ep = emptyRow.Cells[0].AddParagraph("No se encontraron registros para los criterios indicados.");
            ep.Format.Alignment = ParagraphAlignment.Center;
            ep.Format.Font.Italic = true;
        }

        if (model.GrandTotalCells is not null)
            AppendTotalRow(table, cols, model.GrandTotalCells, fontSize + 0.2, isGrandTotal: true);
        else if (table.Rows.Count > 0)
            table.Rows[table.Rows.Count - 1].Borders.Bottom.Width = 1.0;

        var sp = section.AddParagraph();
        sp.Format.SpaceAfter = Unit.FromPoint(5);
    }

    /// <summary>
    /// Agrega una fila de subtotal o total general limpia en blanco y negro con bordes superiores/inferiores.
    /// </summary>
    /// <param name="table">Tabla MigraDoc.</param>
    /// <param name="cols">Columnas.</param>
    /// <param name="cells">Celdas calculadas.</param>
    /// <param name="fontSize">Tamaño de fuente.</param>
    /// <param name="isGrandTotal">Indica si es total general.</param>
    private static void AppendTotalRow(
        Table table,
        IReadOnlyList<ReportColumnDefinition> cols,
        IReadOnlyList<string> cells,
        double fontSize,
        bool isGrandTotal)
    {
        var row = table.AddRow();
        row.Borders.Top.Width = isGrandTotal ? 1.0 : 0.6;
        row.Borders.Bottom.Width = isGrandTotal ? 1.2 : 0.6;
        row.Format.Font.Bold = true;
        row.Format.Font.Size = fontSize;
        for (var c = 0; c < cols.Count; c++)
        {
            var p = row.Cells[c].AddParagraph(cells[c]);
            p.Format.Alignment = c == 0 ? ParagraphAlignment.Left : MapAlignment(cols[c].Alignment);
        }
    }

    /// <summary>
    /// Dibuja el bloque limpio de totales al pie derecho (como Total Monto Pago / Total Registros en ContableDetGtoSep).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildSummaryItems(Section section, ComputedReportModel model)
    {
        if (model.SummaryItems.Count == 0) return;

        var widthCm = GetUsableWidthCm(model.Definition);
        var boxWidth = Math.Min(7.8, widthCm * 0.45);

        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.FromCentimeter(widthCm - boxWidth);
        table.AddColumn(Unit.FromCentimeter(boxWidth * 0.58));
        table.AddColumn(Unit.FromCentimeter(boxWidth * 0.42));

        for (var i = 0; i < model.SummaryItems.Count; i++)
        {
            var item = model.SummaryItems[i];
            var row = table.AddRow();
            row.TopPadding = Unit.FromPoint(2.5);
            row.BottomPadding = Unit.FromPoint(2.5);
            if (item.Emphasized || i == model.SummaryItems.Count - 1)
            {
                row.Borders.Bottom.Width = 1.0;
                row.Borders.Bottom.Color = Colors.Black;
            }
            if (i == 0)
            {
                row.Borders.Top.Width = 0.6;
                row.Borders.Top.Color = Colors.Black;
            }

            var lp = row.Cells[0].AddParagraph(item.Label);
            lp.Format.Font.Size = 8.5;
            lp.Format.Font.Bold = true;

            var vp = row.Cells[1].AddParagraph(item.FormattedValue);
            vp.Format.Alignment = ParagraphAlignment.Right;
            vp.Format.Font.Size = 8.5;
            vp.Format.Font.Bold = true;
        }
    }

    /// <summary>
    /// Dibuja el bloque de notas legales numeradas (/1 a /16) típico de reportes regulatorios SBS.
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private static void BuildFootnotes(Section section, ComputedReportModel model)
    {
        if (model.Definition.Footnotes.Count == 0) return;

        var title = section.AddParagraph("Nota :");
        title.Format.Font.Size = 6.8;
        title.Format.SpaceBefore = Unit.FromPoint(6);
        title.Format.SpaceAfter = Unit.FromPoint(2);

        var widthCm = GetUsableWidthCm(model.Definition);
        var tbl = section.AddTable();
        tbl.AddColumn(Unit.FromCentimeter(0.9));
        tbl.AddColumn(Unit.FromCentimeter(widthCm - 0.9));

        foreach (var note in model.Definition.Footnotes)
        {
            var r = tbl.AddRow();
            r.TopPadding = Unit.FromPoint(0.5);
            r.BottomPadding = Unit.FromPoint(0.5);
            var mp = r.Cells[0].AddParagraph(note.Marker);
            mp.Format.Font.Size = 6.2;
            var tp = r.Cells[1].AddParagraph(note.Text);
            tp.Format.Font.Size = 6.2;
        }
    }

    /// <summary>
    /// Renderiza el bloque de firma (centrada en Endosos/Certificados o alineada a la izquierda en Cartas AFP).
    /// </summary>
    /// <param name="section">Sección del documento.</param>
    /// <param name="model">Modelo calculado.</param>
    private void BuildSignature(Section section, ComputedReportModel model)
    {
        if (model.Definition.Signature is not { } sig) return;

        var align = sig.LeftAligned ? ParagraphAlignment.Left : ParagraphAlignment.Center;

        var block = section.AddParagraph();
        block.Format.SpaceBefore = Unit.FromPoint(20);
        block.Format.Alignment = align;
        block.Format.KeepWithNext = true;

        var sigBytes = assetCache.GetImageBytes(sig.ImageAsset);
        if (sigBytes is { Length: > 0 })
        {
            var img = block.AddImage($"base64:{Convert.ToBase64String(sigBytes)}");
            img.LockAspectRatio = true;
            img.Height = Unit.FromCentimeter(1.8);
        }

        var line = section.AddParagraph("____________________________________");
        line.Format.Alignment = align;
        line.Format.KeepWithNext = true;

        var nameP = section.AddParagraph(sig.SignerName);
        nameP.Format.Alignment = align;
        nameP.Format.Font.Bold = true;
        nameP.Format.Font.Size = 9;
        nameP.Format.KeepWithNext = true;

        if (!string.IsNullOrWhiteSpace(sig.SignerRole))
        {
            var roleP = section.AddParagraph(sig.SignerRole);
            roleP.Format.Alignment = align;
            roleP.Format.Font.Size = 8.5;
        }

        if (!string.IsNullOrWhiteSpace(sig.LegalFootnote))
        {
            var legalP = section.AddParagraph(sig.LegalFootnote);
            legalP.Format.SpaceBefore = Unit.FromPoint(8);
            legalP.Format.Alignment = ParagraphAlignment.Justify;
            legalP.Format.Font.Size = 7;
        }
    }

    /// <summary>
    /// Aplica una marca de agua diagonal semitransparente opcional (solo cuando Watermark se declara explícitamente).
    /// </summary>
    /// <param name="document">Documento PDFsharp.</param>
    /// <param name="watermarkText">Texto de marca de agua.</param>
    /// <param name="fontFamily">Familia tipográfica.</param>
    private static void ApplyWatermark(PdfSharp.Pdf.PdfDocument document, string watermarkText, string fontFamily)
    {
        var font = new XFont(fontFamily, 48, XFontStyleEx.Bold);
        var brush = new XSolidBrush(XColor.FromArgb(30, 120, 120, 120));

        foreach (var page in document.Pages)
        {
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Prepend);
            var size = gfx.MeasureString(watermarkText, font);
            gfx.TranslateTransform(page.Width.Point / 2, page.Height.Point / 2);
            gfx.RotateTransform(-38);
            gfx.TranslateTransform(-page.Width.Point / 2, -page.Height.Point / 2);
            gfx.DrawString(watermarkText, font, brush,
                new XPoint((page.Width.Point - size.Width) / 2, (page.Height.Point - size.Height) / 2));
        }
    }

    /// <summary>
    /// Calcula el ancho útil en centímetros según orientación y márgenes del tema.
    /// </summary>
    /// <param name="def">Definición del reporte.</param>
    /// <returns>Ancho útil en centímetros.</returns>
    private static double GetUsableWidthCm(ReportDefinition def)
    {
        var pageWidth = def.Orientation == ReportOrientation.Landscape ? 29.7 : 21.0;
        var sideMargins = def.Theme switch
        {
            ReportTheme.SeacsaClassic => 2.2,
            ReportTheme.ProtectaFormal => 3.0,
            ReportTheme.ProtectaLetter => 3.8,
            ReportTheme.SbsRegulatory => 1.8,
            _ => 2.4,
        };
        return pageWidth - sideMargins;
    }

    /// <summary>
    /// Traduce la alineación del esquema declarativo a ParagraphAlignment de MigraDoc.
    /// </summary>
    /// <param name="alignment">Alineación solicitada.</param>
    /// <returns>Alineación de MigraDoc.</returns>
    private static ParagraphAlignment MapAlignment(ReportAlignment alignment) => alignment switch
    {
        ReportAlignment.Right => ParagraphAlignment.Right,
        ReportAlignment.Center => ParagraphAlignment.Center,
        _ => ParagraphAlignment.Left,
    };
}
