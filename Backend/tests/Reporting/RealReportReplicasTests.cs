using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PdfSharp.Pdf.IO;
using SIR.Reporting.Abstractions;
using SIR.Reporting.Schema;

namespace SIR.Reporting.Tests;

public sealed class RealReportReplicasTests
{
    private sealed record HerenciaRow(string Concepto, decimal Monto);

    private sealed record GtoSepelioRow(
        string NumPoliza,
        string Cuspp,
        string TipoPension,
        string Moneda,
        string Afp,
        string Nombre,
        string FecPago,
        decimal MtoPago);

    private sealed record ResumenContableRow(
        string TipoMovimiento,
        string Moneda,
        string TipoPrestacion,
        int NumCasos,
        decimal MontoTraspasado);

    private sealed record CartaAfpRow(string Entidad, decimal Fondo, decimal PensionBase);

    private sealed record SbsTasaRow(
        string Poliza, string Cuspp, string Afp, string Devengue, string TipoPen,
        string ModPen, decimal MtoPen, int Dif, int Gar, string Incorp,
        string PriPen, decimal Prima, string Mon, string Tc, string Est, string Tasa);

    private static IPdfReportGenerator CreateGenerator()
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddSIRReporting();
        return services.BuildServiceProvider().GetRequiredService<IPdfReportGenerator>();
    }

    [Fact]
    public async Task Replica01_ProtectaFormal_EndosoHerencia_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PP_RPT_ENDDEFENHERENCIA",
            Version = "v1",
            Theme = ReportTheme.ProtectaFormal,
            Title = "ENDOSO A POLIZA DE RENTA VITALICIA",
            HeaderImageAsset = "Logo-Protecta-Security.png",
            Orientation = ReportOrientation.Portrait,
            HeaderFields =
            [
                new("NUM_POLIZA", "N° Poliza", ReportFieldFormat.Code, RightSide: false),
                new("NUM_ENDOSO", "N° Endoso", ReportFieldFormat.Code, RightSide: false),
                new("VIG_POLIZA", "Vigencia Póliza", ReportFieldFormat.Date, RightSide: true),
                new("VIG_ENDOSO", "Vigencia Endoso", ReportFieldFormat.Date, RightSide: true),
            ],
            SectionBoxes =
            [
                new ReportSectionBoxDefinition(
                    "1.- Antecedentes del Titular",
                    [
                        new("NOMBRE", "Nombre", ReportFieldFormat.Text, false),
                        new("DIRECCION", "Dirección", ReportFieldFormat.Text, false),
                        new("DISTRITO", "Distrito", ReportFieldFormat.Text, false),
                        new("PROVINCIA", "Provincia", ReportFieldFormat.Text, false),
                        new("DEPARTAMENTO", "Departamento", ReportFieldFormat.Text, false),
                        new("IDENTIFICACION", "Identificación", ReportFieldFormat.Text, true),
                        new("TELEFONO", "Teléfono", ReportFieldFormat.Text, true),
                        new("AFP", "AFP", ReportFieldFormat.Text, true),
                        new("MONEDA", "Moneda", ReportFieldFormat.Text, true),
                    ],
                    Columns: 2),
                new ReportSectionBoxDefinition(
                    "2.- Renta Vitalicia",
                    [
                        new("ORIGEN", "Origen", ReportFieldFormat.Text, false),
                        new("COBERTURA", "Cobertura", ReportFieldFormat.Text, false),
                        new("TIPO_PENSION", "Tipo de Pensión", ReportFieldFormat.Text, false),
                        new("MESES_GAR", "Meses Garantizados", ReportFieldFormat.Integer, true),
                        new("MESES_DIF", "Meses Diferidos", ReportFieldFormat.Integer, true),
                    ],
                    Columns: 2),
            ],
            BodyParagraphs =
            [
                "**Descripción del Endoso**",
                "Por medio del presente endoso se deja constancia que, a pedido del titular, según su solicitud de fecha {{VIG_ENDOSO}}, se procede a actualizar lo siguiente :",
                "I. De lo anterior, la Renta Mensual Original era de NS 12741.52 la cual NS 12741.52",
                "II. Por lo que esta queda en NS 12741.52",
                "**PAGO DE PERIODO GARANTIZADO (HERENCIA)**",
            ],
            CenterTable = true,
            TableWidthRatio = 0.56,
            Columns =
            [
                new("Concepto", "Concepto", ReportFieldFormat.Text, ReportAlignment.Right, 1.4),
                new("Monto", "Importe", ReportFieldFormat.Currency, ReportAlignment.Right, 1.0),
            ],
            PostTableSectionBoxes =
            [
                new ReportSectionBoxDefinition(
                    "3.- Prima Unica",
                    [new("PRIMA_UNICA", "Total Prima Cotizada", ReportFieldFormat.Text)],
                    Columns: 1,
                    SingleLineBanner: true),
            ],
            Signature = new ReportSignatureDefinition("Area de Operaciones", null, ImageAsset: null),
        };

        var rows = new HerenciaRow[]
        {
            new("Pensiones no pagadas:", 1_729.51m),
            new("Pensiones futuras no pagadas:", 11_012.01m),
            new("Total a pagar:", 12_741.52m),
        };
        var p = new Dictionary<string, string?>
        {
            ["NUM_POLIZA"] = "0000002269",
            ["NUM_ENDOSO"] = "5",
            ["VIG_POLIZA"] = "20150101",
            ["VIG_ENDOSO"] = "20260319",
            ["NOMBRE"] = "ALEJANDRO SANABRIA QUISPE",
            ["DIRECCION"] = "JR. 24 DE MAYO 108 PASAJE SANTA FE",
            ["DISTRITO"] = "EL TAMBO",
            ["PROVINCIA"] = "HUANCAYO",
            ["DEPARTAMENTO"] = "JUNIN",
            ["IDENTIFICACION"] = "DNI - 44676713",
            ["TELEFONO"] = "064-781231",
            ["AFP"] = "242 - INTEGRA",
            ["MONEDA"] = "NS",
            ["ORIGEN"] = "",
            ["COBERTURA"] = "2 - RENTA TEMPORAL CON RENTA VITALICIA",
            ["TIPO_PENSION"] = "07 - INVALIDEZ PARCIAL",
            ["MESES_GAR"] = "180",
            ["MESES_DIF"] = "24",
            ["PRIMA_UNICA"] = "S/.   132,904.16",
        };

        var result = await generator.GenerateAsync(def, rows, p);
        Assert.True(result.IsSuccess);
        ExportSample("REPLICA_01_PP_Rpt_EndDefEnHerencia.pdf", result.Value.Content);
    }

    [Fact]
    public async Task Replica02_SeacsaClassic_DetalleContableGtoSep_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PP_RPT_CONTABLEDETGTOSEP",
            Version = "v1",
            Theme = ReportTheme.SeacsaClassic,
            Title = "DETALLE DE ARCHIVO CONTABLE",
            Subtitle = "GASTOS DE SEPELIO",
            CompanyName = "Protecta Compañía de Seguros y Reaseguros",
            DivisionName = "División Seguros",
            SystemName = "Sistema Previsional",
            SubsystemName = "Pago de Pensiones",
            Orientation = ReportOrientation.Portrait,
            HeaderFields =
            [
                new("NUM_ARCHIVO", "N° Archivo", ReportFieldFormat.Code),
                new("FEC_CONTABLE", "Fecha Contable", ReportFieldFormat.Text),
                new("FEC_CREA", "Fecha Creación", ReportFieldFormat.Date),
                new("HOR_CREA", "Hora Creación", ReportFieldFormat.Code),
                new("USU_CREA", "Usuario Creación", ReportFieldFormat.Code),
                new("TIP_REG", "Tipo Registro", ReportFieldFormat.Code),
                new("TIP_MOV", "Tipo Movimiento", ReportFieldFormat.Text),
                new("MONEDA", "Moneda", ReportFieldFormat.Code),
            ],
            Columns =
            [
                new("NumPoliza", "N° Póliza", ReportFieldFormat.Code, ReportAlignment.Center, 1.0),
                new("Cuspp", "CUSPP", ReportFieldFormat.Code, ReportAlignment.Center, 1.15),
                new("TipoPension", "T. Pensión", ReportFieldFormat.Text, ReportAlignment.Left, 1.65),
                new("Moneda", "Moned", ReportFieldFormat.Code, ReportAlignment.Center, 0.55),
                new("Afp", "AFP", ReportFieldFormat.Code, ReportAlignment.Center, 0.9),
                new("Nombre", "Nombre", ReportFieldFormat.Text, ReportAlignment.Left, 2.3),
                new("FecPago", "Fec. Pago", ReportFieldFormat.Date, ReportAlignment.Center, 0.9),
                new("MtoPago", "Monto Pago", ReportFieldFormat.Currency, ReportAlignment.Right, 0.95),
            ],
            SummaryItems =
            [
                new("TOTAL_MONTO", "Total Monto Pago", ReportFieldFormat.Currency, false),
                new("TOTAL_REG", "Total Registros", ReportFieldFormat.Integer, true),
            ],
        };

        var rows = new GtoSepelioRow[]
        {
            new("0000000057", "162631JBBNL0", "SOBREVIVENCIA DE JUB. LEG", "NS", "PRIMA", "LUIS ERNESTO BUENAÑO MACHUCA", "20230708", 5100.00m),
            new("0000000320", "194051HSLAN5", "SOBREVIVENCIA DE JUB. ANT", "NS", "PRIMA", "SAIRA RITA SALAZAR MARQUEZ", "20230928", 5311.90m),
            new("0000000405", "483571JAOSE0", "SOBREVIVENCIA DE JUB. ANT", "NS", "PROFUTURO", "MIRKA GABI ARISMENDIZ GUERRERO", "20230712", 3560.00m),
            new("0000001876", "161981CGPIU9", "JUBILACION LEGAL", "NS", "PROFUTURO", "JOSE GUTIERREZ BRIONES", "20230904", 3500.00m),
            new("0000002598", "209421NACAM6", "SOBREVIVENCIA DE JUB. ANT", "NS", "PRIMA", "YOJANA CESPEDES CHUNGA", "20230705", 3000.00m),
        };
        var p = new Dictionary<string, string?>
        {
            ["NUM_ARCHIVO"] = "395",
            ["FEC_CONTABLE"] = "01/07/2023 - 30/09/2023",
            ["FEC_CREA"] = "20231010",
            ["HOR_CREA"] = "10:34:38",
            ["USU_CREA"] = "GMARTINEZ",
            ["TIP_REG"] = "5",
            ["TIP_MOV"] = "41  -  Gastos de Sepelio",
            ["MONEDA"] = "NS",
            ["TOTAL_MONTO"] = rows.Sum(r => r.MtoPago).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["TOTAL_REG"] = rows.Length.ToString(),
        };

        var result = await generator.GenerateAsync(def, rows, p);
        Assert.True(result.IsSuccess);
        ExportSample("REPLICA_02_PP_Rpt_ContableDetGtoSep.pdf", result.Value.Content);
    }

    [Fact]
    public async Task Replica03_SeacsaClassic_ResumenContableConTarjetas_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PP_RPT_CONTABLERESPRIPAG",
            Version = "v1",
            Theme = ReportTheme.SeacsaClassic,
            Title = "RESUMEN DE ARCHIVO CONTABLE",
            Subtitle = "PRIMEROS PAGOS",
            SystemName = "Sistema Previsional",
            SubsystemName = "Producción",
            HeaderFields =
            [
                new("NUM_ARCHIVO", "N° Archivo", ReportFieldFormat.Code),
                new("FEC_CONTABLE", "Fecha Contable", ReportFieldFormat.Text),
                new("FEC_CREA", "Fecha Creación", ReportFieldFormat.Date),
                new("HOR_CREA", "Hora Creación", ReportFieldFormat.Code),
                new("USU_CREA", "Usuario Creación", ReportFieldFormat.Code),
                new("TIP_REG", "Tipo Registro", ReportFieldFormat.Code),
            ],
            GroupSummaryCards = new ReportGroupSummaryCardsDefinition(
                CardTitleField: "TipoPrestacion",
                LeftCountLabel: "N° Casos",
                RightAmountLabel: "Monto Traspasado",
                AmountField: "MontoTraspasado",
                MetaField1Key: "TipoMovimiento",
                MetaField1Label: "Tipo Movimiento",
                MetaField2Key: "Moneda",
                MetaField2Label: "Moneda"),
        };

        var rows = new ResumenContableRow[]
        {
            new("35  -  Primeros Pagos Liquidos", "NS", "Pensión", 4, 12_175.68m),
            new("", "US", "Pensión", 0, 0.00m),
            new("36  -  Primeros Pagos Salud", "NS", "Salud", 0, 0.00m),
            new("", "US", "Salud", 0, 0.00m),
        };
        var p = new Dictionary<string, string?>
        {
            ["NUM_ARCHIVO"] = "1222",
            ["FEC_CONTABLE"] = "01/05/2024 - 07/05/2024",
            ["FEC_CREA"] = "20240507",
            ["HOR_CREA"] = "15:05",
            ["USU_CREA"] = "EPAREDES",
            ["TIP_REG"] = "5",
        };

        var result = await generator.GenerateAsync(def, rows, p);
        Assert.True(result.IsSuccess);
        ExportSample("REPLICA_03_ResumenContable_1222.pdf", result.Value.Content);
    }

    [Fact]
    public async Task Replica04_SeacsaClassic_FichaEnmarcadaRegistroPagos_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PP_RPT_PENSREGISTROPAGOS",
            Version = "v1",
            Theme = ReportTheme.SeacsaClassic,
            Title = "INFORME DE PAGOS A TERCEROS GASTOS DE SEPELIO",
            SectionBoxes =
            [
                new ReportSectionBoxDefinition(
                    "DATOS DEL PENSIONADO",
                    [
                        new("NUM_POLIZA", "N° de Póliza", ReportFieldFormat.Code),
                        new("NUM_ENDOSO", "N° de Endoso", ReportFieldFormat.Integer),
                        new("IDEN_PENS", "Identificación Pensionado", ReportFieldFormat.Code),
                        new("NOM_PENS", "Nombre Pensionado", ReportFieldFormat.Text),
                    ],
                    Columns: 1, TitleInsideBorder: true),
                new ReportSectionBoxDefinition(
                    "ANTECEDENTES DEL RECEPTOR",
                    [
                        new("TIP_PER", "Tipo Persona", ReportFieldFormat.Text),
                        new("IDEN_REC", "Identificación", ReportFieldFormat.Text),
                        new("NOM_REC", "Nombre", ReportFieldFormat.Text),
                        new("DOMICILIO", "Domicilio", ReportFieldFormat.Text),
                        new("DEP", "Departamento", ReportFieldFormat.Text),
                        new("PROV", "Provincia", ReportFieldFormat.Text),
                        new("DIST", "Distrito", ReportFieldFormat.Text),
                    ],
                    Columns: 1, TitleInsideBorder: true),
                new ReportSectionBoxDefinition(
                    "DETALLE DE PAGO",
                    [
                        new("FEC_REC", "Fecha de Recepción", ReportFieldFormat.Date),
                        new("FEC_PAG", "Fecha de Pago", ReportFieldFormat.Date),
                        new("VAL_COB", "Valor Cobrado", ReportFieldFormat.Currency),
                        new("VAL_PAG", "Valor Pagado", ReportFieldFormat.Currency),
                        new("TIP_DOC", "Tipo Dcto. Pago", ReportFieldFormat.Code),
                        new("NUM_DOC", "N° Dcto. Pago", ReportFieldFormat.Code),
                        new("RUC_FUN", "RUC Funeraria", ReportFieldFormat.Code),
                    ],
                    Columns: 1, TitleInsideBorder: true),
                new ReportSectionBoxDefinition(
                    "FORMA DE PAGO",
                    [
                        new("VIA_PAGO", "Vía Pago", ReportFieldFormat.Text),
                        new("SUCURSAL", "Sucursal", ReportFieldFormat.Text),
                        new("TIP_CTA", "Tipo Cuenta", ReportFieldFormat.Text),
                        new("BANCO", "Banco", ReportFieldFormat.Text),
                    ],
                    Columns: 1, TitleInsideBorder: true),
            ],
        };

        var p = new Dictionary<string, string?>
        {
            ["NUM_POLIZA"] = "0000013089", ["NUM_ENDOSO"] = "4", ["IDEN_PENS"] = "42466212", ["NOM_PENS"] = "JOBITA ELVA MEDINA USCA",
            ["TIP_PER"] = "J - PERSONA JURIDICA", ["IDEN_REC"] = "CARNE EXTRANJERIA - 939RI9FI9IF", ["NOM_REC"] = "SANDRA FLORES",
            ["DOMICILIO"] = "JR. PUNO 123", ["DEP"] = "SAN MARTIN", ["PROV"] = "SAN MARTIN", ["DIST"] = "TARAPOTO",
            ["FEC_REC"] = "20260909", ["FEC_PAG"] = "20261010", ["VAL_COB"] = "4401.82", ["VAL_PAG"] = "1209.34",
            ["TIP_DOC"] = "F", ["NUM_DOC"] = "F1-0012498", ["RUC_FUN"] = "103848394992921",
            ["VIA_PAGO"] = "05-CHEQUE CLIENTE", ["SUCURSAL"] = "009 - NO USAR", ["TIP_CTA"] = "00 - SIN INFORMACION", ["BANCO"] = "00 - SIN INFORMACION",
        };

        var result = await generator.GenerateAsync(def, Array.Empty<object>(), p);
        Assert.True(result.IsSuccess);
        ExportSample("REPLICA_04_PP_Rpt_PensRegistroPagos.pdf", result.Value.Content);
    }

    [Fact]
    public async Task Replica05_ProtectaLetter_CartaPrimaAfp_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PD_RPT_INGPRIMAAFP",
            Version = "v1",
            Theme = ReportTheme.ProtectaLetter,
            Title = "Carta de Comunicación de Pensión a AFP",
            HeaderImageAsset = "Logo-Protecta-Security.png",
            LetterHeader = new ReportLetterHeaderDefinition(
                CityDateTemplate: "Surquillo, {{FECHA_LARGA}}",
                RightBadgeTitle: "URGENTE",
                RightBadgeSubtitle: "Area de Operaciones",
                AddresseeLines: ["Señores:", "{{AFP_DESTINO}}", "{{AFP_DIR}}", "{{AFP_DIST}}", "Presente.-"],
                AttentionTemplate: "{{ATENCION}}",
                ReferenceTemplate: "Afiliado: {{AFILIADO}}"),
            BodyParagraphs =
            [
                "Estimados Señores:",
                "Por medio de la presente, les proporcionamos los nuevos montos de pensión, calculados en función al nuevo fondo de S/. {{FONDO_TOTAL}} del Señor(a) de la referencia.",
            ],
            CenterTable = true,
            TableWidthRatio = 0.78,
            Columns =
            [
                new("Entidad", "", ReportFieldFormat.Text, ReportAlignment.Left, 1.3),
                new("Fondo", "Fondo", ReportFieldFormat.Currency, ReportAlignment.Center, 1.0),
                new("PensionBase", "Pensión Base", ReportFieldFormat.Currency, ReportAlignment.Center, 1.0),
            ],
            PostTableParagraphs =
            [
                "Sin otro particular, quedamos a su disposición.",
                "Cordialmente,",
            ],
            Signature = new ReportSignatureDefinition(
                "Marioly Aguilera Rosado",
                "Protecta S.A. Compañía de Seguros y Reaseguros",
                "PP_Firma.jpg",
                LeftAligned: true),
        };

        var rows = new CartaAfpRow[]
        {
            new("AFP", 48_999.02m, 1_371.42m),
            new("PROTECTA", 155_577.32m, 685.71m),
        };
        var p = new Dictionary<string, string?>
        {
            ["FECHA_LARGA"] = "05 de noviembre de 2026",
            ["AFP_DESTINO"] = "A.F.P PRIMA",
            ["AFP_DIR"] = "CALLE CHINCHON 980",
            ["AFP_DIST"] = "SAN ISIDRO",
            ["ATENCION"] = "SRA. MARIELA NOVOA SANDOVAL",
            ["AFILIADO"] = "PABLO VEGA ROMERO",
            ["FONDO_TOTAL"] = "204,576.34",
        };

        var result = await generator.GenerateAsync(def, rows, p);
        Assert.True(result.IsSuccess);
        ExportSample("REPLICA_05_PD_Rpt_IngPrimaAfp.pdf", result.Value.Content);
    }

    [Fact]
    public async Task Replica06_SbsRegulatory_TasasCotizacion_MatchesRealLayout()
    {
        var generator = CreateGenerator();
        var def = new ReportDefinition
        {
            ReportCode = "PD_RPT_SBSTASACOT",
            Version = "v1",
            Theme = ReportTheme.SbsRegulatory,
            Title = "INFORMACIÓN DE LAS TASAS DE COTIZACIÓN EN EL MERCADO DE RENTAS VITALICIAS DEL SPP",
            Orientation = ReportOrientation.Landscape,
            Columns =
            [
                new("Poliza", "N° de\nPóliza", ReportFieldFormat.Code, ReportAlignment.Center, 1.0, SubHeader: "/2"),
                new("Cuspp", "CUSPP del\nAfiliado", ReportFieldFormat.Code, ReportAlignment.Center, 1.2, SubHeader: "/3"),
                new("Afp", "AFP", ReportFieldFormat.Code, ReportAlignment.Center, 0.55, SubHeader: "/4"),
                new("Devengue", "Fecha de\nDevengue", ReportFieldFormat.Code, ReportAlignment.Center, 0.95, SubHeader: "/5"),
                new("TipoPen", "Tipo de\nPensión", ReportFieldFormat.Code, ReportAlignment.Center, 0.65, SubHeader: "/6"),
                new("ModPen", "Modalidad de\nPensión", ReportFieldFormat.Code, ReportAlignment.Center, 0.75, SubHeader: "/7"),
                new("MtoPen", "Monto de\nPensión", ReportFieldFormat.Currency, ReportAlignment.Right, 0.9, SubHeader: "/8"),
                new("Dif", "Periodo\nDiferido", ReportFieldFormat.Integer, ReportAlignment.Center, 0.6, SubHeader: "/9"),
                new("Gar", "Periodo\nGarantizado", ReportFieldFormat.Integer, ReportAlignment.Center, 0.7, SubHeader: "/9"),
                new("Incorp", "Fecha de\nIncorporación", ReportFieldFormat.Code, ReportAlignment.Center, 0.95, SubHeader: "/10"),
                new("PriPen", "Fecha primera\npensión", ReportFieldFormat.Code, ReportAlignment.Center, 0.95, SubHeader: "/11"),
                new("Prima", "Prima Única", ReportFieldFormat.Currency, ReportAlignment.Right, 1.05, SubHeader: "/12"),
                new("Mon", "Moneda", ReportFieldFormat.Code, ReportAlignment.Center, 0.55, SubHeader: "/13"),
                new("Tc", "Tipo de\nCambio", ReportFieldFormat.Code, ReportAlignment.Right, 0.75, SubHeader: "/14"),
                new("Est", "Estado", ReportFieldFormat.Code, ReportAlignment.Center, 0.6, SubHeader: "/15"),
                new("Tasa", "Tasa de\nCotización", ReportFieldFormat.Code, ReportAlignment.Right, 0.75, SubHeader: "/16"),
            ],
            Footnotes =
            [
                new("/1", "Se incluye información de las pensiones de jubilación, de invalidez y de sobrevivencia ganadas en concurso por la compañía durante el mes reportado."),
                new("/2", "Número o código de la póliza asignada por la compañía."),
                new("/3", "Código único de identificación de los afiliados al Sistema Privado de Pensiones (SPP), Resolución N° 080-98-EF/SAFP."),
                new("/4", "Consignar la Administradora de Fondo de Pensiones (AFP) del afiliado: IN Integra, PR Profuturo, PRI Prima, HA Habitat."),
                new("/15", "Consignar 'PT' en los casos en que el monto de la prima única ya fue transferido por la AFP a la aseguradora; 'PNT' en caso contrario."),
                new("/16", "Tasa de cotización expresada en tanto por uno y con 4 decimales. Todas las fechas deben estar en formato dd/mm/aaaa."),
            ],
        };

        var rows = new SbsTasaRow[]
        {
            new("0000013916", "211321HRGIC0", "PR", "01-12-2024", "JL", "RVDG", 798.06m, 1, 15, "06-01-2025", "01/12/2025", 165_266.61m, "03", "1.0000", "PT", "0.0505"),
            new("0000013923", "587991ARCOI3", "PR", "01-12-2024", "SCC", "RVIG", 698.93m, 0, 15, "08-01-2025", "01/12/2024", 297_349.87m, "03", "1.0000", "PT", "0.0604"),
            new("0000014818", "225961JGHAN5", "PR", "19-01-2024", "SCC", "RVDG", 366.42m, 1, 15, "09-10-2025", "19/01/2025", 76_679.16m, "03", "1.0000", "PNT", "0.0541"),
        };

        var result = await generator.GenerateAsync(def, rows);
        Assert.True(result.IsSuccess);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(result.Value.Content, 0, 5));

        using var ms = new MemoryStream(result.Value.Content);
        using var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import);
        Assert.Equal(1, pdf.PageCount);

        ExportSample("REPLICA_06_PD_Rpt_SbsTasaCot.pdf", result.Value.Content);
    }

    private static void ExportSample(string fileName, byte[] content)
    {
        var dir = Environment.GetEnvironmentVariable("SIR_EXPORT_SAMPLES_DIR");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, fileName), content);
    }
}
