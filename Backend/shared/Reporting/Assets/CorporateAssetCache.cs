using System.Collections.Concurrent;
using System.Reflection;

namespace SIR.Reporting.Assets;

public sealed class CorporateAssetCache
{
    private readonly ConcurrentDictionary<string, byte[]?> cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Assembly assembly = typeof(CorporateAssetCache).Assembly;

    /// <summary>
    /// Obtiene una imagen corporativa desde caché Singleton en RAM (cero lecturas de disco por petición en IIS).
    /// </summary>
    /// <param name="assetName">Nombre del archivo de imagen (por ejemplo Hoja-Membretada-header-.jpg o PP_Firma.jpg).</param>
    /// <returns>Bytes de la imagen o nulo si no existe el recurso.</returns>
    public byte[]? GetImageBytes(string? assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName)) return null;
        return cache.GetOrAdd(assetName.Trim(), LoadEmbeddedImage);
    }

    /// <summary>
    /// Devuelve una imagen corporativa codificada como Data URI Base64 para incrustarla en HTML/Scriban.
    /// </summary>
    /// <param name="assetName">Nombre del archivo de imagen.</param>
    /// <returns>Cadena data:image/...;base64,... o nulo si no existe.</returns>
    public string? GetImageDataUri(string? assetName)
    {
        var bytes = GetImageBytes(assetName);
        if (bytes is null || bytes.Length == 0) return null;

        var mime = assetName!.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? "image/png"
            : "image/jpeg";
        return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
    }

    /// <summary>
    /// Carga por única vez un recurso gráfico embebido dentro del ensamblado SIR.Reporting.
    /// </summary>
    /// <param name="assetName">Nombre del recurso.</param>
    /// <returns>Contenido binario o nulo si no se encuentra.</returns>
    private byte[]? LoadEmbeddedImage(string assetName)
    {
        var resourceName = $"SIR.Reporting.Assets.Images.{assetName}";
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return null;

        using var memory = new MemoryStream((int)stream.Length);
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
