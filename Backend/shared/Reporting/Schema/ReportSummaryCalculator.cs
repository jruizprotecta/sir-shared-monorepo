using System.Collections.Concurrent;
using System.Reflection;

namespace SIR.Reporting.Schema;

public sealed record ComputedHeaderField(string Label, string FormattedValue, bool RightSide = false);

public sealed record ComputedSectionBox(
    string Title,
    IReadOnlyList<ComputedHeaderField> Fields,
    int Columns,
    bool TitleInsideBorder,
    bool SingleLineBanner);

public sealed record ComputedLetterHeader(
    string? CityDate,
    string? RightBadgeTitle,
    string? RightBadgeSubtitle,
    IReadOnlyList<string> AddresseeLines,
    string? Attention,
    string? Reference,
    bool ShowDashedDivider);

public sealed record ComputedSummaryCard(
    IReadOnlyList<ComputedHeaderField> MetaFields,
    string CardTitle,
    string LeftLabel,
    string LeftValue,
    string RightLabel,
    string RightValue);

public sealed record ComputedSummaryItem(string Label, string FormattedValue, bool Emphasized);

public sealed record ComputedRow(IReadOnlyList<string> Cells);

public sealed record ComputedGroup(
    string GroupKey,
    string GroupTitle,
    IReadOnlyList<ComputedRow> Rows,
    IReadOnlyList<string>? SubtotalCells);

public sealed record ComputedChartBar(string Label, decimal Value, string FormattedValue);

public sealed record ComputedChart(string Title, string? Subtitle, IReadOnlyList<ComputedChartBar> Bars);

public sealed record ComputedReportModel(
    ReportDefinition Definition,
    DateTimeOffset GeneratedAtUtc,
    ComputedLetterHeader? LetterHeader,
    IReadOnlyList<ComputedHeaderField> HeaderFields,
    IReadOnlyList<ComputedSectionBox> SectionBoxes,
    IReadOnlyList<string> BodyParagraphs,
    IReadOnlyList<ComputedGroup> Groups,
    IReadOnlyList<string>? GrandTotalCells,
    IReadOnlyList<ComputedSummaryCard> SummaryCards,
    IReadOnlyList<ComputedSectionBox> PostTableSectionBoxes,
    IReadOnlyList<string> PostTableParagraphs,
    ComputedChart? Chart,
    IReadOnlyList<ComputedSummaryItem> SummaryItems,
    int TotalRows);

public static class ReportSummaryCalculator
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, PropertyInfo>> PropertyCache = new();

    /// <summary>
    /// Transforma una colección tipada de DTOs en el modelo inmutable calculado (bloques, secciones,
    /// tarjetas de resumen contable, filas formateadas, grupos, totales y gráfico) 100% en memoria.
    /// </summary>
    /// <typeparam name="TItem">Tipo del DTO o entidad de dominio.</typeparam>
    /// <param name="definition">Definición declarativa del reporte.</param>
    /// <param name="items">Colección de filas en memoria.</param>
    /// <param name="parameters">Parámetros y metadatos del encabezado.</param>
    /// <param name="generatedAtUtc">Marca de tiempo UTC de emisión.</param>
    /// <returns>Modelo listo para ser renderizado por cualquier adaptador PDF o HTML.</returns>
    public static ComputedReportModel Compute<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, string?>? parameters,
        DateTimeOffset generatedAtUtc)
    {
        var safeParams = parameters is null
            ? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string?>(parameters, StringComparer.OrdinalIgnoreCase);

        var letterHeader = BuildLetterHeader(definition, safeParams);
        var headerFields = BuildFields(definition.HeaderFields, safeParams, definition.CurrencySymbol, fallbackToAllParams: definition.SectionBoxes.Count == 0 && definition.LetterHeader is null);
        var sectionBoxes = BuildSectionBoxes(definition.SectionBoxes, safeParams, definition.CurrencySymbol);
        var postSectionBoxes = BuildSectionBoxes(definition.PostTableSectionBoxes, safeParams, definition.CurrencySymbol);
        var bodyParagraphs = definition.BodyParagraphs
            .Select(p => SeacsaValueFormatter.Interpolate(p, safeParams))
            .ToArray();
        var postParagraphs = definition.PostTableParagraphs
            .Select(p => SeacsaValueFormatter.Interpolate(p, safeParams))
            .ToArray();

        var props = GetProperties(typeof(TItem));
        var columns = definition.Columns;

        var rawRows = new List<(object? GroupRaw, object?[] Values)>(items.Count);
        foreach (var item in items)
        {
            var groupRaw = string.IsNullOrWhiteSpace(definition.GroupByField)
                ? null
                : ReadValue(item, definition.GroupByField, props);

            var values = new object?[columns.Count];
            for (var c = 0; c < columns.Count; c++)
                values[c] = ReadValue(item, columns[c].Field, props);

            rawRows.Add((groupRaw, values));
        }

        var groups = BuildGroups(definition, rawRows);
        var grandTotal = BuildTotalRow(definition, rawRows.Select(r => r.Values), "TOTAL GENERAL");
        var summaryCards = BuildSummaryCards(definition, items, props);
        var chart = BuildChart(definition, items, props);
        var summaryItems = BuildSummaryItems(definition, safeParams);

        return new ComputedReportModel(
            Definition: definition,
            GeneratedAtUtc: generatedAtUtc,
            LetterHeader: letterHeader,
            HeaderFields: headerFields,
            SectionBoxes: sectionBoxes,
            BodyParagraphs: bodyParagraphs,
            Groups: groups,
            GrandTotalCells: grandTotal,
            SummaryCards: summaryCards,
            PostTableSectionBoxes: postSectionBoxes,
            PostTableParagraphs: postParagraphs,
            Chart: chart,
            SummaryItems: summaryItems,
            TotalRows: items.Count);
    }

    /// <summary>
    /// Construye el encabezado interpolado de una carta formal (Familia ProtectaLetter).
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="parameters">Parámetros disponibles.</param>
    /// <returns>Encabezado de carta o nulo si no aplica.</returns>
    private static ComputedLetterHeader? BuildLetterHeader(
        ReportDefinition definition,
        IReadOnlyDictionary<string, string?> parameters)
    {
        if (definition.LetterHeader is not { } lh) return null;

        return new ComputedLetterHeader(
            CityDate: lh.CityDateTemplate is null ? null : SeacsaValueFormatter.Interpolate(lh.CityDateTemplate, parameters),
            RightBadgeTitle: lh.RightBadgeTitle,
            RightBadgeSubtitle: lh.RightBadgeSubtitle,
            AddresseeLines: lh.AddresseeLines.Select(l => SeacsaValueFormatter.Interpolate(l, parameters)).Where(l => !string.IsNullOrWhiteSpace(l)).ToArray(),
            Attention: lh.AttentionTemplate is null ? null : SeacsaValueFormatter.Interpolate(lh.AttentionTemplate, parameters),
            Reference: lh.ReferenceTemplate is null ? null : SeacsaValueFormatter.Interpolate(lh.ReferenceTemplate, parameters),
            ShowDashedDivider: lh.ShowDashedDivider);
    }

    /// <summary>
    /// Construye las cajas de sección con campos clave-valor (por ejemplo Endosos o Fichas de Pago a Terceros).
    /// </summary>
    /// <param name="boxes">Definiciones de cajas.</param>
    /// <param name="parameters">Parámetros recibidos.</param>
    /// <param name="currencySymbol">Símbolo monetario.</param>
    /// <returns>Secciones formateadas.</returns>
    private static IReadOnlyList<ComputedSectionBox> BuildSectionBoxes(
        IReadOnlyList<ReportSectionBoxDefinition> boxes,
        IReadOnlyDictionary<string, string?> parameters,
        string currencySymbol)
    {
        if (boxes.Count == 0) return [];
        return boxes.Select(b => new ComputedSectionBox(
            b.Title,
            BuildFields(b.Fields, parameters, currencySymbol, fallbackToAllParams: false),
            Math.Clamp(b.Columns, 1, 2),
            b.TitleInsideBorder,
            b.SingleLineBanner)).ToArray();
    }

    /// <summary>
    /// Resuelve y formatea un conjunto de campos clave-valor.
    /// </summary>
    /// <param name="fields">Campos declarados.</param>
    /// <param name="parameters">Parámetros disponibles.</param>
    /// <param name="currencySymbol">Símbolo monetario.</param>
    /// <param name="fallbackToAllParams">Indica si se muestran todos los parámetros cuando no hay campos explícitos.</param>
    /// <returns>Campos formateados.</returns>
    private static IReadOnlyList<ComputedHeaderField> BuildFields(
        IReadOnlyList<ReportHeaderField> fields,
        IReadOnlyDictionary<string, string?> parameters,
        string currencySymbol,
        bool fallbackToAllParams)
    {
        if (fields.Count == 0)
        {
            if (!fallbackToAllParams) return [];
            return parameters
                .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
                .Select(kv => new ComputedHeaderField(AutoSchemaBuilder.ToHumanLabel(kv.Key), kv.Value!))
                .ToArray();
        }

        return fields
            .Select(h =>
            {
                parameters.TryGetValue(h.Key, out var raw);
                var formatted = SeacsaValueFormatter.Format(raw, h.Format, currencySymbol);
                return new ComputedHeaderField(h.Label, formatted, h.RightSide);
            })
            .ToArray();
    }

    /// <summary>
    /// Construye tarjetas de resumen por grupo (como Resumen de Archivo Contable: N° Casos | Monto Traspasado).
    /// </summary>
    /// <typeparam name="TItem">Tipo de fila.</typeparam>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="items">Filas en memoria.</param>
    /// <param name="props">Mapa de propiedades.</param>
    /// <returns>Lista de tarjetas de resumen.</returns>
    private static IReadOnlyList<ComputedSummaryCard> BuildSummaryCards<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, PropertyInfo> props)
    {
        if (definition.GroupSummaryCards is not { } cfg || items.Count == 0) return [];

        var cards = new List<ComputedSummaryCard>();
        foreach (var item in items)
        {
            var meta = new List<ComputedHeaderField>();
            if (!string.IsNullOrWhiteSpace(cfg.MetaField1Key))
            {
                var v1 = ReadValue(item, cfg.MetaField1Key, props)?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(v1))
                    meta.Add(new ComputedHeaderField(cfg.MetaField1Label ?? cfg.MetaField1Key, v1));
            }
            if (!string.IsNullOrWhiteSpace(cfg.MetaField2Key))
            {
                var v2 = ReadValue(item, cfg.MetaField2Key, props)?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(v2))
                    meta.Add(new ComputedHeaderField(cfg.MetaField2Label ?? cfg.MetaField2Key, v2));
            }

            var cardTitle = ReadValue(item, cfg.CardTitleField, props)?.ToString()?.Trim() ?? string.Empty;
            var countVal = ReadValue(item, "NumCasos", props) ?? ReadValue(item, "Casos", props) ?? ReadValue(item, "Count", props) ?? 0;
            var amountVal = ReadValue(item, cfg.AmountField, props) ?? 0m;

            cards.Add(new ComputedSummaryCard(
                meta,
                cardTitle,
                cfg.LeftCountLabel,
                SeacsaValueFormatter.Format(countVal, ReportFieldFormat.Integer),
                cfg.RightAmountLabel,
                SeacsaValueFormatter.Format(amountVal, ReportFieldFormat.Currency, definition.CurrencySymbol)));
        }

        return cards;
    }

    /// <summary>
    /// Construye el bloque de resumen final (por ejemplo Total Monto Pago y Total Registros).
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="parameters">Parámetros con los totales calculados.</param>
    /// <returns>Elementos de resumen formateados.</returns>
    private static IReadOnlyList<ComputedSummaryItem> BuildSummaryItems(
        ReportDefinition definition,
        IReadOnlyDictionary<string, string?> parameters)
    {
        return definition.SummaryItems
            .Select(s =>
            {
                parameters.TryGetValue(s.Key, out var raw);
                var formatted = SeacsaValueFormatter.Format(raw, s.Format, definition.CurrencySymbol);
                return new ComputedSummaryItem(s.Label, formatted, s.Emphasized);
            })
            .ToArray();
    }

    /// <summary>
    /// Agrupa las filas cuando GroupByField está definido y calcula subtotales por grupo.
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="rawRows">Filas extraídas de los DTOs.</param>
    /// <returns>Grupos listos para renderizarse.</returns>
    private static IReadOnlyList<ComputedGroup> BuildGroups(
        ReportDefinition definition,
        List<(object? GroupRaw, object?[] Values)> rawRows)
    {
        if (definition.Columns.Count == 0) return [];

        if (string.IsNullOrWhiteSpace(definition.GroupByField))
        {
            var rows = rawRows.Select(r => FormatRow(definition, r.Values)).ToArray();
            return [new ComputedGroup(string.Empty, string.Empty, rows, null)];
        }

        var grouped = new List<ComputedGroup>();
        foreach (var bucket in rawRows.GroupBy(r => r.GroupRaw?.ToString()?.Trim() ?? "SIN CLASIFICAR"))
        {
            var formattedRows = bucket.Select(r => FormatRow(definition, r.Values)).ToArray();
            var prefix = string.IsNullOrWhiteSpace(definition.GroupLabelPrefix)
                ? AutoSchemaBuilder.ToHumanLabel(definition.GroupByField)
                : definition.GroupLabelPrefix;
            var subtotal = BuildTotalRow(definition, bucket.Select(r => r.Values), $"Subtotal {bucket.Key}");
            grouped.Add(new ComputedGroup(bucket.Key, $"{prefix}: {bucket.Key} ({formattedRows.Length} reg.)", formattedRows, subtotal));
        }

        return grouped;
    }

    /// <summary>
    /// Formatea cada celda de una fila según la definición de columna.
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="values">Valores crudos de la fila.</param>
    /// <returns>Fila con cadenas formateadas.</returns>
    private static ComputedRow FormatRow(ReportDefinition definition, object?[] values)
    {
        var cells = new string[definition.Columns.Count];
        for (var c = 0; c < definition.Columns.Count; c++)
        {
            var col = definition.Columns[c];
            cells[c] = SeacsaValueFormatter.Format(values[c], col.Format);
        }
        return new ComputedRow(cells);
    }

    /// <summary>
    /// Calcula una fila de subtotal o total general si al menos una columna tiene agregación configurada.
    /// </summary>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="rowValues">Conjunto de filas a agregar.</param>
    /// <param name="label">Etiqueta de la primera columna.</param>
    /// <returns>Celdas del total o nulo si ninguna columna se totaliza.</returns>
    private static IReadOnlyList<string>? BuildTotalRow(
        ReportDefinition definition,
        IEnumerable<object?[]> rowValues,
        string label)
    {
        var cols = definition.Columns;
        if (cols.Count == 0 || cols.All(c => c.Aggregate == ReportAggregate.None)) return null;

        var sums = new decimal[cols.Count];
        var counts = new int[cols.Count];
        foreach (var row in rowValues)
        {
            for (var c = 0; c < cols.Count; c++)
            {
                if (cols[c].Aggregate == ReportAggregate.Sum && SeacsaValueFormatter.TryToDecimal(row[c], out var num))
                    sums[c] += num;
                else if (cols[c].Aggregate == ReportAggregate.Count && row[c] is not null)
                    counts[c]++;
            }
        }

        var cells = new string[cols.Count];
        cells[0] = label;
        for (var c = 1; c < cols.Count; c++)
        {
            cells[c] = cols[c].Aggregate switch
            {
                ReportAggregate.Sum => SeacsaValueFormatter.Format(sums[c], cols[c].Format, definition.CurrencySymbol),
                ReportAggregate.Count => SeacsaValueFormatter.Format(counts[c], ReportFieldFormat.Integer),
                _ => string.Empty,
            };
        }
        return cells;
    }

    /// <summary>
    /// Calcula las series agregadas del gráfico de barras cuando la definición declara una sección Chart.
    /// </summary>
    /// <typeparam name="TItem">Tipo del elemento.</typeparam>
    /// <param name="definition">Definición del reporte.</param>
    /// <param name="items">Filas en memoria.</param>
    /// <param name="props">Mapa de propiedades en caché.</param>
    /// <returns>Modelo de gráfico o nulo si no aplica.</returns>
    private static ComputedChart? BuildChart<TItem>(
        ReportDefinition definition,
        IReadOnlyList<TItem> items,
        IReadOnlyDictionary<string, PropertyInfo> props)
    {
        if (definition.Chart is not { } chartDef || items.Count == 0) return null;

        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var cat = ReadValue(item, chartDef.CategoryField, props)?.ToString()?.Trim();
            if (string.IsNullOrEmpty(cat)) cat = "OTROS";

            var rawVal = ReadValue(item, chartDef.ValueField, props);
            if (!SeacsaValueFormatter.TryToDecimal(rawVal, out var val)) val = 0m;

            totals[cat] = totals.TryGetValue(cat, out var acc) ? acc + val : val;
        }

        var bars = totals
            .OrderByDescending(kv => kv.Value)
            .Take(Math.Max(1, chartDef.MaxCategories))
            .Select(kv => new ComputedChartBar(
                kv.Key,
                kv.Value,
                SeacsaValueFormatter.Format(kv.Value, ReportFieldFormat.Currency, definition.CurrencySymbol)))
            .ToArray();

        return bars.Length == 0 ? null : new ComputedChart(chartDef.Title, chartDef.Subtitle, bars);
    }

    /// <summary>
    /// Obtiene y cachea el mapa de propiedades públicas del tipo por nombre y por SourceColumnAttribute.
    /// </summary>
    /// <param name="type">Tipo del DTO.</param>
    /// <returns>Diccionario insensible a mayúsculas.</returns>
    private static IReadOnlyDictionary<string, PropertyInfo> GetProperties(Type type) =>
        PropertyCache.GetOrAdd(type, static t =>
        {
            var map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                map[prop.Name] = prop;
                if (prop.GetCustomAttribute<SIR.SharedKernel.Data.SourceColumnAttribute>() is { Name.Length: > 0 } src)
                    map[src.Name] = prop;
            }
            return map;
        });

    /// <summary>
    /// Lee un campo desde un diccionario dinámico o desde las propiedades cacheadas de un DTO tipado.
    /// </summary>
    /// <typeparam name="TItem">Tipo del elemento.</typeparam>
    /// <param name="item">Instancia de la fila.</param>
    /// <param name="fieldName">Nombre del campo o columna Oracle.</param>
    /// <param name="props">Mapa de propiedades cacheadas.</param>
    /// <returns>Valor leído o nulo.</returns>
    private static object? ReadValue<TItem>(TItem item, string fieldName, IReadOnlyDictionary<string, PropertyInfo> props)
    {
        if (item is null) return null;
        if (item is IReadOnlyDictionary<string, object?> roDict)
            return roDict.TryGetValue(fieldName, out var v) ? v : null;
        if (item is IDictionary<string, object?> dict)
            return dict.TryGetValue(fieldName, out var v) ? v : null;

        return props.TryGetValue(fieldName, out var prop) ? prop.GetValue(item) : null;
    }
}
