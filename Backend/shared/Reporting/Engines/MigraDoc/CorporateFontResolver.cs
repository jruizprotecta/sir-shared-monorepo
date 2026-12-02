using System.Collections.Concurrent;
using PdfSharp.Fonts;

namespace SIR.Reporting.Engines.MigraDoc;

public sealed class CorporateFontResolver : IFontResolver
{
    public const string SansFamily = "SIRCorporateSans";
    public const string SerifFamily = "SIRCorporateSerif";
    public const string DefaultFamily = SerifFamily;

    private static readonly object Sync = new();
    private static bool registered;

    private readonly ConcurrentDictionary<string, byte[]> fontBytes = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? customFontsDirectory;

    /// <summary>
    /// Crea el resolvedor híbrido de fuentes Serif (Times New Roman / Liberation Serif) y Sans (Arial / Liberation Sans)
    /// para IIS Windows Server y contenedores Linux.
    /// </summary>
    /// <param name="customFontsDirectory">Directorio opcional con fuentes .ttf corporativas.</param>
    public CorporateFontResolver(string? customFontsDirectory = null)
    {
        this.customFontsDirectory = customFontsDirectory;
    }

    /// <summary>
    /// Registra de forma idempotente el resolvedor de fuentes global en PDFsharp.
    /// </summary>
    /// <param name="customFontsDirectory">Carpeta opcional de archivos .ttf.</param>
    public static void EnsureRegistered(string? customFontsDirectory = null)
    {
        if (registered) return;
        lock (Sync)
        {
            if (registered) return;
            GlobalFontSettings.FontResolver = new CorporateFontResolver(customFontsDirectory);
            registered = true;
        }
    }

    /// <summary>
    /// Resuelve familias Serif (informes clásicos SEACSA y SBS) y Sans (documentos formales y cartas Protecta).
    /// </summary>
    /// <param name="familyName">Nombre de la familia solicitada.</param>
    /// <param name="bold">Indica si se requiere negrita.</param>
    /// <param name="italic">Indica si se requiere cursiva.</param>
    /// <returns>Descriptor de cara tipográfica para PDFsharp.</returns>
    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
    {
        var isSerif = familyName.Equals(SerifFamily, StringComparison.OrdinalIgnoreCase)
            || familyName.Contains("Times", StringComparison.OrdinalIgnoreCase)
            || familyName.Contains("Serif", StringComparison.OrdinalIgnoreCase);

        var prefix = isSerif ? "serif" : "sans";
        var suffix = (bold, italic) switch
        {
            (true, true) => "bi",
            (true, false) => "b",
            (false, true) => "i",
            _ => "r",
        };
        return new FontResolverInfo($"{prefix}#{suffix}");
    }

    /// <summary>
    /// Obtiene los bytes TTF en caché para la cara tipográfica resuelta desde C:\Windows\Fonts o directorios Linux.
    /// </summary>
    /// <param name="faceName">Identificador devuelto por ResolveTypeface.</param>
    /// <returns>Contenido binario TTF de la fuente.</returns>
    public byte[]? GetFont(string faceName) =>
        fontBytes.GetOrAdd(faceName, LoadFontBytes);

    /// <summary>
    /// Busca y carga el archivo .ttf correspondiente priorizando la carpeta configurada, Windows Fonts y Linux.
    /// </summary>
    /// <param name="faceName">Clave interna de estilo tipográfico.</param>
    /// <returns>Bytes de la fuente TTF.</returns>
    private byte[] LoadFontBytes(string faceName)
    {
        var candidates = faceName switch
        {
            "serif#b" => new[] { "timesbd.ttf", "LiberationSerif-Bold.ttf", "DejaVuSerif-Bold.ttf", "georgia.ttf" },
            "serif#i" => new[] { "timesi.ttf", "LiberationSerif-Italic.ttf", "DejaVuSerif-Italic.ttf", "georgiai.ttf" },
            "serif#bi" => new[] { "timesbi.ttf", "LiberationSerif-BoldItalic.ttf", "DejaVuSerif-BoldItalic.ttf", "georgiaz.ttf" },
            "serif#r" => new[] { "times.ttf", "LiberationSerif-Regular.ttf", "DejaVuSerif.ttf", "georgia.ttf" },
            "sans#b" => new[] { "arialbd.ttf", "calibrib.ttf", "segoeuib.ttf", "LiberationSans-Bold.ttf", "DejaVuSans-Bold.ttf" },
            "sans#i" => new[] { "ariali.ttf", "calibrii.ttf", "segoeuii.ttf", "LiberationSans-Italic.ttf", "DejaVuSans-Oblique.ttf" },
            "sans#bi" => new[] { "arialbi.ttf", "calibriz.ttf", "segoeuiz.ttf", "LiberationSans-BoldItalic.ttf", "DejaVuSans-BoldOblique.ttf" },
            _ => new[] { "arial.ttf", "calibri.ttf", "segoeui.ttf", "LiberationSans-Regular.ttf", "DejaVuSans.ttf" },
        };

        var searchDirs = new List<string>();
        if (!string.IsNullOrWhiteSpace(customFontsDirectory))
            searchDirs.Add(customFontsDirectory);

        var winFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!string.IsNullOrWhiteSpace(winFonts))
            searchDirs.Add(winFonts);

        searchDirs.Add("/usr/share/fonts/truetype/liberation");
        searchDirs.Add("/usr/share/fonts/truetype/dejavu");
        searchDirs.Add("/usr/share/fonts");

        foreach (var dir in searchDirs.Where(Directory.Exists))
        {
            foreach (var file in candidates)
            {
                var directPath = Path.Combine(dir, file);
                if (File.Exists(directPath))
                    return File.ReadAllBytes(directPath);
            }
        }

        if (faceName.StartsWith("serif#", StringComparison.Ordinal) && faceName != "serif#r")
            return LoadFontBytes("serif#r");
        if (faceName == "serif#r")
            return LoadFontBytes("sans#r");
        if (faceName != "sans#r")
            return LoadFontBytes("sans#r");

        throw new InvalidOperationException(
            "No se encontró ninguna fuente TTF compatible (Times New Roman, Arial, Liberation o DejaVu). " +
            "Configure Reporting:CustomFontsDirectory con archivos .ttf válidos.");
    }
}
