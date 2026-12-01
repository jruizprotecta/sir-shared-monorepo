using System.Globalization;
using Microsoft.Extensions.Configuration;
using SIR.SharedKernel.Exceptions;
using SIR.SharedKernel.Results;

namespace SIR.Data.Oracle;

public sealed class RepositoryOptions(IConfiguration configuration)
{
    private const string Dependency = "Oracle";

    public bool Demo { get; } = configuration["Execution:Mode"] == "Demo";

    public decimal SuccessCode => Demo
        ? 0
        : configuration.GetValue<decimal?>("Oracle:SuccessCode")
            ?? throw new InvalidOperationException("Confirmar Oracle:SuccessCode.");

    public int MessageSize => configuration.GetValue("Oracle:MessageSize", 4000);

    public string? AffectedPeriodsSeparator => Demo ? "," : configuration["Oracle:AffectedPeriodsSeparator"];

    /// <summary>
    /// Exige que la operación figure en Oracle:ConfirmedOperations antes de ejecutarla.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    public void Require(string id)
    {
        if (!Demo && !(configuration.GetSection("Oracle:ConfirmedOperations").Get<string[]>() ?? []).Contains(id))
            throw new DependencyUnavailableException(Dependency, $"La firma y transacción de {id} requieren confirmación.");
    }

    /// <summary>
    /// Exige confirmar que el procedimiento de modificación preserva la auditoría de creación.
    /// </summary>
    public void RequireUpdateAuditConfirmed()
    {
        if (!Demo && !configuration.GetValue<bool>("Oracle:UpdateAuditConfirmed"))
            throw new DependencyUnavailableException(Dependency, "Confirmar que la modificación preserva la auditoría de creación.");
    }

    /// <summary>
    /// Exige el mapeo explícito de columnas del cursor de la operación.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    public void RequireCursorMapping(string id)
    {
        if (!Demo && !configuration.GetSection($"Oracle:CursorMappings:{id}").GetChildren().Any())
            throw new DependencyUnavailableException(Dependency, $"Falta confirmar el mapeo de columnas de {id}.");
    }

    /// <summary>
    /// Exige la confirmación del retorno y del significado de una función.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    public void RequireMeaning(string id)
    {
        if (Demo) return;
        if (configuration.GetValue<decimal?>($"Oracle:FunctionTrueValues:{id}") is null
            || !(configuration.GetSection("Oracle:FunctionMeaningsConfirmed").Get<string[]>() ?? []).Contains(id))
            throw new DependencyUnavailableException(Dependency, $"Confirmar retorno y significado de {id}.");
    }

    /// <summary>
    /// Interpreta el retorno de una función según sus valores verdadero y falso configurados.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    /// <param name="value">Valor devuelto por la función.</param>
    /// <returns>Valor lógico de la función.</returns>
    public bool Interpret(string id, decimal? value)
    {
        RequireMeaning(id);
        var trueValue = Demo ? 1 : configuration.GetValue<decimal>($"Oracle:FunctionTrueValues:{id}");
        var falseValue = Demo
            ? 0
            : configuration.GetValue<decimal?>($"Oracle:FunctionFalseValues:{id}")
                ?? throw new DependencyUnavailableException(Dependency, $"Falta definir el valor falso de {id}.");
        if (value == trueValue) return true;
        if (value == falseValue) return false;
        throw new InvalidDataException("La función devolvió un valor fuera del contrato.");
    }

    /// <summary>
    /// Formatos aceptados para una columna de fecha en texto.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    /// <param name="column">Columna del cursor.</param>
    /// <returns>Formatos configurados o yyyyMMdd y yyyy-MM-dd.</returns>
    public string[] DateFormats(string id, string column) =>
        configuration.GetSection($"Oracle:CursorDateFormats:{id}:{column}").Get<string[]>() ?? ["yyyyMMdd", "yyyy-MM-dd"];

    /// <summary>
    /// Mapeo columna del cursor → atributo JSON configurado en Oracle:CursorMappings.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    /// <returns>Mapeo configurado; vacío si no existe.</returns>
    public Dictionary<string, string> Aliases(string id) =>
        configuration.GetSection($"Oracle:CursorMappings:{id}").Get<Dictionary<string, string>>()
            ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Traduce el código de un package al error público configurado en Oracle:Errors:{id}:{código}
    /// (Status 404, 409 o 422, Code y Message). Cualquier otro código es una falla técnica.
    /// En Demo, 404 y 409 se traducen directamente.
    /// </summary>
    /// <param name="id">Identificador de la operación.</param>
    /// <param name="code">Código devuelto por el package.</param>
    /// <returns>Error público sin texto técnico.</returns>
    public Error Translate(string id, decimal? code)
    {
        if (Demo && code == 404) return Error.NotFound("E-PLT-0404", "No se encontró el recurso.");
        if (Demo && code == 409) return Error.Conflict("E-PLT-0409", "La operación entra en conflicto con el estado actual.");

        var key = $"Oracle:Errors:{id}:{code?.ToString(CultureInfo.InvariantCulture)}";
        var errorCode = configuration[key + ":Code"] ?? "E-PLT-0422";
        var message = configuration[key + ":Message"] ?? "No se pudo completar la operación.";
        return configuration.GetValue<int?>(key + ":Status") switch
        {
            404 => Error.NotFound(errorCode, message),
            409 => Error.Conflict(errorCode, message),
            422 => Error.BusinessRule(errorCode, message),
            _ => Error.Failure(ErrorCodes.InternalError, "El package no pudo completar la operación."),
        };
    }
}
