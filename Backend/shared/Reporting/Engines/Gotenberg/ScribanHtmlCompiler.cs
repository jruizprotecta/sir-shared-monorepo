using System.Net;
using System.Reflection;
using System.Text;
using Scriban;
using Scriban.Runtime;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Assets;
using SIR.Reporting.Charts;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Engines.Gotenberg;

public sealed class ScribanHtmlCompiler(CorporateAssetCache assetCache) : IPdfEngineAdapter
{
    private static readonly Lazy<Template> MasterTemplate = new(LoadMasterTemplate);

    public ReportEngineKind EngineKind => ReportEngineKind.HtmlPreview;

    /// <summary>
    /// Compila el modelo del reporte en HTML5 imprimible con CSS @page y gráfico SVG vectorial
    /// respetando el tema visual real de Protecta / SEACSA.
    /// </summary>
    /// <param name="model">Modelo calculado del reporte.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <param name="cancellationToken">Señal de cancelación.</param>
    /// <returns>HTML UTF-8 en bytes y tipo MIME text/html.</returns>
    public Task<(byte[] Content, string ContentType)> RenderAsync(
        ComputedReportModel model,
        string correlationId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var html = CompileHtml(model, correlationId);
        return Task.FromResult((Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8"));
    }

    /// <summary>
    /// Genera el documento HTML5 escapando automáticamente textos de usuario e incrustando imágenes y SVG.
    /// </summary>
    /// <param name="model">Modelo calculado.</param>
    /// <param name="correlationId">Correlación HTTP.</param>
    /// <returns>Cadena HTML5 completa.</returns>
    public string CompileHtml(ComputedReportModel model, string correlationId)
    {
        var def = model.Definition;
        var svg = model.Chart is null ? string.Empty : SeacsaSvgChartBuilder.BuildHorizontalBarSvg(model.Chart);
        var themeKey = def.Theme switch
        {
            ReportTheme.ProtectaFormal => "protecta_formal",
            ReportTheme.ProtectaLetter => "protecta_letter",
            ReportTheme.SbsRegulatory => "sbs_regulatory",
            ReportTheme.ProtectaMemo => "protecta_memo",
            ReportTheme.ProtectaForm => "protecta_form",
            _ => "seacsa_classic",
        };
        var fontCss = def.Theme is ReportTheme.ProtectaFormal or ReportTheme.ProtectaLetter
            ? "Arial, \"Liberation Sans\", sans-serif"
            : "\"Times New Roman\", \"Liberation Serif\", Georgia, serif";

        var resolvedLogoPos = def.LogoPosition != ReportLogoPosition.Auto
            ? def.LogoPosition
            : def.Theme switch
            {
                ReportTheme.ProtectaFormal => ReportLogoPosition.Left,
                ReportTheme.ProtectaLetter => ReportLogoPosition.Right,
                _ => ReportLogoPosition.None,
            };

        var logoName = resolvedLogoPos == ReportLogoPosition.None
            ? null
            : (string.IsNullOrWhiteSpace(def.HeaderImageAsset) ? "Logo-Protecta-Security.png" : def.HeaderImageAsset);

        var templateModel = new
        {
            theme = themeKey,
            font_css = fontCss,
            logo_position = resolvedLogoPos.ToString().ToLowerInvariant(),
            title = WebUtility.HtmlEncode(def.Title),
            subtitle = WebUtility.HtmlEncode(def.Subtitle ?? string.Empty),
            company_name = WebUtility.HtmlEncode(def.CompanyName),
            division_name = WebUtility.HtmlEncode(def.DivisionName),
            system_name = WebUtility.HtmlEncode(def.SystemName),
            subsystem_name = WebUtility.HtmlEncode(def.SubsystemName),
            table_title = WebUtility.HtmlEncode(def.TableTitle ?? string.Empty),
            report_code = WebUtility.HtmlEncode(def.ReportCode),
            version = WebUtility.HtmlEncode(def.Version),
            orientation = def.Orientation == ReportOrientation.Landscape ? "landscape" : "portrait",
            watermark = WebUtility.HtmlEncode(def.Watermark ?? string.Empty),
            watermark_layer = def.WatermarkLayer.ToString().ToLowerInvariant(),
            generated_date = model.GeneratedAtUtc.ToOffset(TimeSpan.FromHours(-5)).ToString("dd/MM/yyyy"),
            total_rows = model.TotalRows,
            correlation_id = WebUtility.HtmlEncode(correlationId),
            header_image_uri = assetCache.GetImageDataUri(logoName),
            letter_header = model.LetterHeader is null
                ? null
                : new
                {
                    city_date = WebUtility.HtmlEncode(model.LetterHeader.CityDate ?? string.Empty),
                    right_badge_title = WebUtility.HtmlEncode(model.LetterHeader.RightBadgeTitle ?? string.Empty),
                    right_badge_subtitle = WebUtility.HtmlEncode(model.LetterHeader.RightBadgeSubtitle ?? string.Empty),
                    addressee_lines = model.LetterHeader.AddresseeLines.Select(WebUtility.HtmlEncode).ToArray(),
                    attention = WebUtility.HtmlEncode(model.LetterHeader.Attention ?? string.Empty),
                    reference = WebUtility.HtmlEncode(model.LetterHeader.Reference ?? string.Empty),
                    show_dashed_divider = model.LetterHeader.ShowDashedDivider,
                },
            memo_header = model.MemoHeader is null
                ? null
                : new
                {
                    from = WebUtility.HtmlEncode(model.MemoHeader.From),
                    to = WebUtility.HtmlEncode(model.MemoHeader.To),
                    date = WebUtility.HtmlEncode(model.MemoHeader.Date),
                    subject = WebUtility.HtmlEncode(model.MemoHeader.Subject),
                },
            header_fields = model.HeaderFields.Select(f => new
            {
                label = WebUtility.HtmlEncode(f.Label),
                formatted_value = WebUtility.HtmlEncode(f.FormattedValue),
            }).ToArray(),
            section_boxes = MapSectionBoxes(model.SectionBoxes),
            form_sections = model.FormSections.Select(fs => new
            {
                banner_title = WebUtility.HtmlEncode(fs.BannerTitle),
                checkbox_rows = fs.CheckboxRows.Select(cr => new
                {
                    label = WebUtility.HtmlEncode(cr.Label),
                    options = cr.Options.Select(o => new
                    {
                        label = WebUtility.HtmlEncode(o.Label),
                        is_checked = o.IsChecked,
                    }).ToArray(),
                }).ToArray(),
                field_rows = fs.FieldRows.Select(fr => new
                {
                    cells = fr.Cells.Select(c => new
                    {
                        label = WebUtility.HtmlEncode(c.Label),
                        formatted_value = WebUtility.HtmlEncode(c.FormattedValue),
                    }).ToArray(),
                }).ToArray(),
                paragraphs = fs.Paragraphs.Select(WebUtility.HtmlEncode).ToArray(),
                centered_highlight = WebUtility.HtmlEncode(fs.CenteredHighlight ?? string.Empty),
            }).ToArray(),
            post_section_boxes = MapSectionBoxes(model.PostTableSectionBoxes),
            body_paragraphs = model.BodyParagraphs.Select(p => WebUtility.HtmlEncode(p.Trim('*'))).ToArray(),
            post_paragraphs = model.PostTableParagraphs.Select(p => WebUtility.HtmlEncode(p.Trim('*'))).ToArray(),
            summary_cards = model.SummaryCards.Select(c => new
            {
                meta_fields = c.MetaFields.Select(mf => new
                {
                    label = WebUtility.HtmlEncode(mf.Label),
                    formatted_value = WebUtility.HtmlEncode(mf.FormattedValue),
                }).ToArray(),
                card_title = WebUtility.HtmlEncode(c.CardTitle),
                left_label = WebUtility.HtmlEncode(c.LeftLabel),
                left_value = WebUtility.HtmlEncode(c.LeftValue),
                right_label = WebUtility.HtmlEncode(c.RightLabel),
                right_value = WebUtility.HtmlEncode(c.RightValue),
            }).ToArray(),
            has_sub_headers = def.Columns.Any(c => !string.IsNullOrWhiteSpace(c.SubHeader)),
            columns = def.Columns.Select(c => new
            {
                label = WebUtility.HtmlEncode(c.Label),
                sub_header = WebUtility.HtmlEncode(c.SubHeader ?? string.Empty),
                align = c.Alignment.ToString().ToLowerInvariant(),
            }).ToArray(),
            groups = model.Groups.Select(g => new
            {
                group_title = WebUtility.HtmlEncode(g.GroupTitle),
                rows = g.Rows.Select(r => new
                {
                    cells = r.Cells.Select(WebUtility.HtmlEncode).ToArray(),
                }).ToArray(),
                subtotal_cells = g.SubtotalCells?.Select(WebUtility.HtmlEncode).ToArray(),
            }).ToArray(),
            grand_total_cells = model.GrandTotalCells?.Select(WebUtility.HtmlEncode).ToArray(),
            additional_tables = model.AdditionalTables.Select(at => new
            {
                title = WebUtility.HtmlEncode(at.Title ?? string.Empty),
                columns = at.Columns.Select(c => new
                {
                    label = WebUtility.HtmlEncode(c.Label),
                    align = c.Alignment.ToString().ToLowerInvariant(),
                }).ToArray(),
                rows = at.Rows.Select(r => new
                {
                    cells = r.Cells.Select(WebUtility.HtmlEncode).ToArray(),
                }).ToArray(),
                grand_total_cells = at.GrandTotalCells?.Select(WebUtility.HtmlEncode).ToArray(),
            }).ToArray(),
            summary_items = model.SummaryItems.Select(s => new
            {
                label = WebUtility.HtmlEncode(s.Label),
                formatted_value = WebUtility.HtmlEncode(s.FormattedValue),
                emphasized = s.Emphasized,
            }).ToArray(),
            footnotes = def.Footnotes.Select(fn => new
            {
                marker = WebUtility.HtmlEncode(fn.Marker),
                text = WebUtility.HtmlEncode(fn.Text),
            }).ToArray(),
            chart_svg = svg,
            signature = def.Signature is null
                ? null
                : new
                {
                    signer_name = WebUtility.HtmlEncode(def.Signature.SignerName),
                    signer_role = WebUtility.HtmlEncode(def.Signature.SignerRole ?? string.Empty),
                    image_uri = assetCache.GetImageDataUri(def.Signature.ImageAsset),
                    left_aligned = def.Signature.LeftAligned,
                    right_aligned = def.Signature.RightAligned,
                    show_line = def.Signature.ShowLine,
                    closing_text = WebUtility.HtmlEncode(def.Signature.ClosingText ?? string.Empty),
                },
            signature_grid = def.SignatureGrid is null
                ? null
                : new
                {
                    box_labels = def.SignatureGrid.BoxLabels.Select(WebUtility.HtmlEncode).ToArray(),
                },
            footer_location_date = WebUtility.HtmlEncode(model.FooterLocationDate ?? string.Empty),
        };

        var scriptObject = new ScriptObject();
        scriptObject.Import(templateModel, renamer: member => member.Name);

        var context = new TemplateContext
        {
            MemberRenamer = member => member.Name,
            LoopLimit = Math.Max(10_000, (model.TotalRows + 64) * (def.Columns.Count + 4)),
            RecursiveLimit = 50,
        };
        context.PushGlobal(scriptObject);

        return MasterTemplate.Value.Render(context);
    }

    /// <summary>
    /// Convierte cajas de sección a objetos escapados en HTML para Scriban.
    /// </summary>
    /// <param name="boxes">Secciones calculadas.</param>
    /// <returns>Arreglo listo para Scriban.</returns>
    private static object[] MapSectionBoxes(IReadOnlyList<ComputedSectionBox> boxes) =>
        boxes.Select(b => (object)new
        {
            title = WebUtility.HtmlEncode(b.Title),
            title_inside_border = b.TitleInsideBorder,
            fields = b.Fields.Select(f => new
            {
                label = WebUtility.HtmlEncode(f.Label),
                formatted_value = WebUtility.HtmlEncode(f.FormattedValue),
            }).ToArray(),
        }).ToArray();

    /// <summary>
    /// Carga y compila una única vez la plantilla maestra Scriban embebida en el ensamblado.
    /// </summary>
    /// <returns>Plantilla Scriban lista para renderizado concurrente.</returns>
    private static Template LoadMasterTemplate()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resource = "SIR.Reporting.Engines.Gotenberg.MasterTemplate.scriban.html";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"No se encontró la plantilla embebida {resource}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var parsed = Template.Parse(reader.ReadToEnd());
        if (parsed.HasErrors)
            throw new InvalidOperationException($"Error al compilar MasterTemplate.scriban.html: {string.Join("; ", parsed.Messages)}");
        return parsed;
    }
}
