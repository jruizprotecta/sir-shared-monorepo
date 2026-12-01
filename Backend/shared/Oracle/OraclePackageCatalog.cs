using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace SIR.Data.Oracle;

public readonly record struct OraclePackageKey(string Value);

public sealed class OraclePackageCatalog
{
    private static readonly Regex Identifier = new(@"\A[A-Za-z][A-Za-z0-9_$#]*\z", RegexOptions.CultureInvariant);
    private readonly IReadOnlyDictionary<string, string> packages;

    /// <summary>
    /// Conserva los nombres físicos validados.
    /// </summary>
    /// <param name="packages">Clave lógica y nombre físico (esquema.package).</param>
    private OraclePackageCatalog(IReadOnlyDictionary<string, string> packages) => this.packages = packages;

    /// <summary>
    /// Carga los destinos y valida que el servicio tenga configurados todos los packages requeridos.
    /// </summary>
    /// <param name="configuration">Configuración raíz del servicio.</param>
    /// <param name="requiredPackages">Claves lógicas de los packages usados por el servicio.</param>
    /// <returns>Catálogo validado.</returns>
    public static OraclePackageCatalog Load(IConfiguration configuration, params OraclePackageKey[] requiredPackages)
    {
        var schemas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var schema in configuration.GetSection("Oracle:Schemas").GetChildren())
            schemas.Add(schema.Key, ReadIdentifier(schema.Value, schema.Path));

        var packages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in configuration.GetSection("Oracle:Packages").GetChildren())
        {
            var name = ReadIdentifier(package["Name"], $"{package.Path}:Name");
            var schemaKey = package["SchemaKey"];
            if (schemaKey is not null)
            {
                if (!schemas.TryGetValue(schemaKey, out var schema))
                    throw new InvalidOperationException($"{package.Path}:SchemaKey debe referenciar una entrada de Oracle:Schemas.");
                name = $"{schema}.{name}";
            }
            packages.Add(package.Key, name);
        }

        foreach (var key in requiredPackages)
        {
            if (!packages.ContainsKey(key.Value))
                throw new InvalidOperationException($"Falta configurar Oracle:Packages:{key.Value}.");
        }
        return new OraclePackageCatalog(packages);
    }

    /// <summary>
    /// Asocia el catálogo al ejecutor o a la sesión activa para preparar llamadas.
    /// </summary>
    /// <param name="executor">Ejecutor o sesión.</param>
    /// <returns>Fábrica de llamadas.</returns>
    public OracleCallFactory Bind(IOracleExecutor executor) => new(this, executor);

    /// <summary>
    /// Resuelve el nombre físico que se enviará a Oracle.
    /// </summary>
    /// <param name="package">Clave lógica del package.</param>
    /// <param name="routine">Nombre del procedimiento o función.</param>
    /// <returns>Nombre completo esquema.package.rutina.</returns>
    internal string ResolveRoutine(OraclePackageKey package, string routine)
    {
        if (!packages.TryGetValue(package.Value, out var name))
            throw new InvalidOperationException($"Falta configurar Oracle:Packages:{package.Value}.");
        return $"{name}.{routine}";
    }

    /// <summary>
    /// Valida un identificador Oracle simple sin comillas.
    /// </summary>
    /// <param name="value">Nombre del esquema o package.</param>
    /// <param name="path">Ruta de configuración del valor.</param>
    /// <returns>Identificador validado.</returns>
    private static string ReadIdentifier(string? value, string path)
    {
        if (value is null || !Identifier.IsMatch(value))
            throw new InvalidOperationException($"{path} debe contener un identificador Oracle simple sin comillas.");
        return value;
    }
}

public sealed class OracleCallFactory
{
    private readonly OraclePackageCatalog catalog;
    private readonly IOracleExecutor executor;

    /// <summary>
    /// Asocia el catálogo y el ejecutor de una operación.
    /// </summary>
    /// <param name="catalog">Destinos validados del servicio.</param>
    /// <param name="executor">Ejecutor o sesión.</param>
    internal OracleCallFactory(OraclePackageCatalog catalog, IOracleExecutor executor)
    {
        this.catalog = catalog;
        this.executor = executor;
    }

    /// <summary>
    /// Prepara la llamada a un procedimiento del package indicado.
    /// </summary>
    /// <param name="package">Clave lógica del package.</param>
    /// <param name="routine">Nombre físico del procedimiento.</param>
    /// <returns>Llamada fluida.</returns>
    public OracleCall Procedure(OraclePackageKey package, string routine) => executor.Procedure(catalog.ResolveRoutine(package, routine));

    /// <summary>
    /// Prepara la llamada a una función del package indicado.
    /// </summary>
    /// <param name="package">Clave lógica del package.</param>
    /// <param name="routine">Nombre físico de la función.</param>
    /// <returns>Llamada fluida.</returns>
    public OracleCall Function(OraclePackageKey package, string routine) => executor.Function(catalog.ResolveRoutine(package, routine));
}
