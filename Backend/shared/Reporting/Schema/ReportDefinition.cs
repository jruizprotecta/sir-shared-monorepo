using System.Text.Json;
using System.Text.Json.Serialization;

namespace SIR.Reporting.Schema;

/// <summary>
/// Temas visuales reales relevados de los reportes oficiales de Protecta Security / SEACSA.
/// </summary>
public enum ReportTheme
{
    /// <summary>
    /// Informe clásico SEACSA en blanco y negro (Times New Roman, cabecera compañía/división, título subrayado,
    /// Fecha/Pág. 1/N a la derecha, tabla con bordes negros y pie Sistema Previsional / Subsistema).
    /// </summary>
    SeacsaClassic,

    /// <summary>
    /// Documento formal legal (Endosos, Pólizas) con logo Protecta Security arriba izquierda, Arial,
    /// secciones numeradas en recuadros, párrafos legales y línea de firma.
    /// </summary>
    ProtectaFormal,

    /// <summary>
    /// Carta formal a AFPs o clientes con logo Protecta Security arriba derecha, sello de urgencia,
    /// bloque de destinatario, separador punteado, tabla compacta y firma digitalizada.
    /// </summary>
    ProtectaLetter,

    /// <summary>
    /// Reporte regulatorio oficial SBS (Times New Roman compacto, horizontal, tabla estricta B/N con
    /// doble fila de cabecera /2../16 y notas legales numeradas al pie).
    /// </summary>
    SbsRegulatory,

    /// <summary>
    /// Memorándum interno corporativo Protecta (título centrado subrayado MEMORANDUM N°, bloque
    /// De/Para/Fecha/Motivo con línea divisoria, párrafos, detalle clave-valor y firma a la derecha).
    /// </summary>
    ProtectaMemo,

    /// <summary>
    /// Formulario oficial Protecta (título subrayado, encabezados de sección en barra negra con texto blanco,
    /// filas de checkboxes [x]/[ ], cuadrículas de campos y cuadro de firmas/huella digital al pie).
    /// </summary>
    ProtectaForm,
}

/// <summary>
/// Posición del logo corporativo en la cabecera del reporte.
/// </summary>
public enum ReportLogoPosition
{
    /// <summary>
    /// Usa la posición por defecto del tema seleccionado.
    /// </summary>
    Auto,

    /// <summary>
    /// Logo alineado a la izquierda (por ejemplo Endosos).
    /// </summary>
    Left,

    /// <summary>
    /// Logo alineado a la derecha (por ejemplo Pólizas, Cartas AFP, Boletas).
    /// </summary>
    Right,

    /// <summary>
    /// Sin logo (para documentos impresos sobre hoja membretada preimpresa).
    /// </summary>
    None,
}

/// <summary>
/// Capa de renderizado de la marca de agua respecto al contenido del documento.
/// </summary>
public enum ReportWatermarkLayer
{
    /// <summary>
    /// Detrás del texto y las tablas (fondo de página).
    /// </summary>
    Behind,

    /// <summary>
    /// Delante del contenido con transparencia alfa (visible incluso sobre imágenes con fondo blanco).
    /// </summary>
    Front,
}

/// <summary>
/// Arquetipo estructural del reporte.
/// </summary>
public enum ReportArchetype
{
    /// <summary>
    /// Listado tabular / libro contable multipágina.
    /// </summary>
    Tabular,

    /// <summary>
    /// Comprobante, liquidación o ficha por bloques/secciones.
    /// </summary>
    Voucher,

    /// <summary>
    /// Certificado, constancia, endoso o carta formal.
    /// </summary>
    Certificate,
}

/// <summary>
/// Orientación física de la página A4.
/// </summary>
public enum ReportOrientation
{
    /// <summary>
    /// Vertical (A4 Portrait).
    /// </summary>
    Portrait,

    /// <summary>
    /// Horizontal (A4 Landscape), recomendada a partir de 9 columnas.
    /// </summary>
    Landscape,
}

/// <summary>
/// Formato de presentación de cada columna o campo.
/// </summary>
public enum ReportFieldFormat
{
    /// <summary>
    /// Texto general alineado a la izquierda.
    /// </summary>
    Text,

    /// <summary>
    /// Código o identificador centrado.
    /// </summary>
    Code,

    /// <summary>
    /// Número entero sin decimales alineado a la derecha.
    /// </summary>
    Integer,

    /// <summary>
    /// Importe monetario o decimal con separador de miles y dos decimales alineado a la derecha.
    /// </summary>
    Currency,

    /// <summary>
    /// Fecha formateada como dd/MM/yyyy (soporta DateOnly, DateTime, ISO y YYYYMMDD legado).
    /// </summary>
    Date,

    /// <summary>
    /// Periodo YYYYMM formateado como YYYY-MM.
    /// </summary>
    Period,
}

/// <summary>
/// Alineación horizontal de celda.
/// </summary>
public enum ReportAlignment
{
    /// <summary>
    /// Alineado a la izquierda.
    /// </summary>
    Left,

    /// <summary>
    /// Centrado.
    /// </summary>
    Center,

    /// <summary>
    /// Alineado a la derecha.
    /// </summary>
    Right,
}

/// <summary>
/// Función de agregación para subtotales y totales generales.
/// </summary>
public enum ReportAggregate
{
    /// <summary>
    /// Sin agregación.
    /// </summary>
    None,

    /// <summary>
    /// Suma aritmética de la columna.
    /// </summary>
    Sum,

    /// <summary>
    /// Conteo de registros no nulos.
    /// </summary>
    Count,
}

public sealed record ReportDefinition
{
    public required string ReportCode { get; init; }

    public string Version { get; init; } = "v1";

    public ReportTheme Theme { get; init; } = ReportTheme.SeacsaClassic;

    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public string CompanyName { get; init; } = "Protecta S.A. Compañía de Seguros y Reaseguros";

    public string DivisionName { get; init; } = "División Seguros";

    public string SystemName { get; init; } = "Sistema Previsional";

    public string SubsystemName { get; init; } = "Pago de Pensiones";

    public ReportArchetype Archetype { get; init; } = ReportArchetype.Tabular;

    public ReportOrientation Orientation { get; init; } = ReportOrientation.Portrait;

    public string? Watermark { get; init; }

    public ReportWatermarkLayer WatermarkLayer { get; init; } = ReportWatermarkLayer.Behind;

    public string? HeaderImageAsset { get; init; }

    public ReportLogoPosition LogoPosition { get; init; } = ReportLogoPosition.Auto;

    public string? FooterImageAsset { get; init; }

    public string CurrencySymbol { get; init; } = string.Empty;

    public ReportLetterHeaderDefinition? LetterHeader { get; init; }

    public ReportMemoHeaderDefinition? MemoHeader { get; init; }

    public IReadOnlyList<ReportHeaderField> HeaderFields { get; init; } = [];

    public IReadOnlyList<ReportSectionBoxDefinition> SectionBoxes { get; init; } = [];

    public IReadOnlyList<ReportFormSectionDefinition> FormSections { get; init; } = [];

    public IReadOnlyList<string> BodyParagraphs { get; init; } = [];

    public string? TableTitle { get; init; }

    public bool CenterTable { get; init; }

    public double? TableWidthRatio { get; init; }

    public IReadOnlyList<ReportColumnDefinition> Columns { get; init; } = [];

    public string? GroupByField { get; init; }

    public string? GroupLabelPrefix { get; init; }

    public ReportGroupSummaryCardsDefinition? GroupSummaryCards { get; init; }

    public IReadOnlyList<ReportAdditionalTableDefinition> AdditionalTables { get; init; } = [];

    public IReadOnlyList<ReportSectionBoxDefinition> PostTableSectionBoxes { get; init; } = [];

    public IReadOnlyList<string> PostTableParagraphs { get; init; } = [];

    public ReportChartDefinition? Chart { get; init; }

    public IReadOnlyList<ReportSummaryItemDefinition> SummaryItems { get; init; } = [];

    public IReadOnlyList<ReportFootnoteItem> Footnotes { get; init; } = [];

    public ReportSignatureDefinition? Signature { get; init; }

    public ReportSignatureGridDefinition? SignatureGrid { get; init; }

    public string? FooterLocationDateTemplate { get; init; }

    /// <summary>
    /// Serializa la definición a JSON UTF-8 indentado para versionarla en Git (.report.json).
    /// </summary>
    /// <returns>Representación JSON de la definición.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, ReportDefinitionJson.Options);

    /// <summary>
    /// Deserializa una definición declarativa desde su contenido JSON (.report.json).
    /// </summary>
    /// <param name="json">Contenido JSON UTF-8.</param>
    /// <returns>Definición lista para renderizarse.</returns>
    public static ReportDefinition FromJson(string json) =>
        JsonSerializer.Deserialize<ReportDefinition>(json, ReportDefinitionJson.Options)
        ?? throw new InvalidOperationException("La definición del reporte JSON está vacía o es inválida.");
}

public sealed record ReportHeaderField(
    string Key,
    string Label,
    ReportFieldFormat Format = ReportFieldFormat.Text,
    bool RightSide = false);

public sealed record ReportSectionBoxDefinition(
    string Title,
    IReadOnlyList<ReportHeaderField> Fields,
    int Columns = 1,
    bool TitleInsideBorder = false,
    bool SingleLineBanner = false);

public sealed record ReportLetterHeaderDefinition(
    string? CityDateTemplate,
    string? RightBadgeTitle,
    string? RightBadgeSubtitle,
    IReadOnlyList<string> AddresseeLines,
    string? AttentionTemplate = null,
    string? ReferenceTemplate = null,
    bool ShowDashedDivider = true);

public sealed record ReportGroupSummaryCardsDefinition(
    string CardTitleField,
    string LeftCountLabel,
    string RightAmountLabel,
    string AmountField,
    string? MetaField1Key = null,
    string? MetaField1Label = null,
    string? MetaField2Key = null,
    string? MetaField2Label = null);

public sealed record ReportColumnDefinition(
    string Field,
    string Label,
    ReportFieldFormat Format = ReportFieldFormat.Text,
    ReportAlignment Alignment = ReportAlignment.Left,
    double WidthWeight = 1.0,
    ReportAggregate Aggregate = ReportAggregate.None,
    string? SubHeader = null);

public sealed record ReportChartDefinition(
    string Title,
    string CategoryField,
    string ValueField,
    int MaxCategories = 8,
    string? Subtitle = null);

public sealed record ReportSummaryItemDefinition(
    string Key,
    string Label,
    ReportFieldFormat Format = ReportFieldFormat.Currency,
    bool Emphasized = false);

public sealed record ReportFootnoteItem(string Marker, string Text);

public sealed record ReportSignatureDefinition(
    string SignerName,
    string? SignerRole = null,
    string? ImageAsset = null,
    string? LegalFootnote = null,
    bool LeftAligned = false,
    bool RightAligned = false,
    bool ShowLine = true,
    string? ClosingText = null);

public sealed record ReportMemoHeaderDefinition(
    string FromTemplate,
    string ToTemplate,
    string DateTemplate,
    string SubjectTemplate);

public sealed record ReportCheckboxOption(
    string Label,
    string Key,
    string CheckedValue = "true");

public sealed record ReportCheckboxRowDefinition(
    string Label,
    IReadOnlyList<ReportCheckboxOption> Options);

public sealed record ReportFormFieldRow(
    IReadOnlyList<ReportHeaderField> Cells);

public sealed record ReportFormSectionDefinition(
    string BannerTitle,
    IReadOnlyList<ReportCheckboxRowDefinition>? CheckboxRows = null,
    IReadOnlyList<ReportFormFieldRow>? FieldRows = null,
    IReadOnlyList<string>? Paragraphs = null,
    string? CenteredHighlightTemplate = null);

public sealed record ReportAdditionalTableDefinition(
    string Key,
    string? Title,
    IReadOnlyList<ReportColumnDefinition> Columns);

public sealed record ReportSignatureGridDefinition(
    IReadOnlyList<string> BoxLabels,
    double BoxHeightCm = 2.0);

internal static class ReportDefinitionJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };
}
