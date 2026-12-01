namespace SIR.SharedKernel.Data;

/// <summary>
/// Formato especial de una columna heredada.
/// </summary>
public enum ColumnFormat
{

    /// <summary>
    /// Sin conversión adicional.
    /// </summary>
    None,

    /// <summary>
    /// Texto heredado yyyyMMdd convertido a fecha ISO yyyy-MM-dd. Si no es válido se conserva sin cambios.
    /// </summary>
    LegacyDate,

    /// <summary>
    /// Número o texto 0/1 convertido a booleano.
    /// </summary>
    Flag,
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class SourceColumnAttribute(string name, ColumnFormat format = ColumnFormat.None) : Attribute
{
    public string Name { get; } = name;

    public ColumnFormat Format { get; } = format;
}
