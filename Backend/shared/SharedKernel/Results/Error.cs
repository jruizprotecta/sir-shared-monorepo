namespace SIR.SharedKernel.Results;

/// <summary>
/// Clasificación del error. La capa HTTP la traduce al código de estado correspondiente.
/// </summary>
public enum ErrorType
{

    /// <summary>
    /// Dato de entrada inválido; se traduce a 400.
    /// </summary>
    Validation,

    /// <summary>
    /// Recurso inexistente; se traduce a 404.
    /// </summary>
    NotFound,

    /// <summary>
    /// Duplicado o estado incompatible; se traduce a 409.
    /// </summary>
    Conflict,

    /// <summary>
    /// Regla de negocio incumplida; se traduce a 422.
    /// </summary>
    BusinessRule,

    /// <summary>
    /// Error técnico; se traduce a 500 con un mensaje genérico.
    /// </summary>
    Failure,

    /// <summary>
    /// Credenciales inválidas en la emisión de tokens; se traduce a 401.
    /// </summary>
    Unauthorized,

    /// <summary>
    /// Identidad válida sin permiso para la operación; se traduce a 403.
    /// </summary>
    Forbidden,
}

public sealed record Error(string Code, string Message, ErrorType Type)
{
    public const string GenericFailureMessage =
        "Ocurrió un error técnico. Comuníquese con soporte indicando el X-Correlation-ID.";

    /// <summary>
    /// Crea un error de validación de datos de entrada.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Error clasificado como validación.</returns>
    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    /// <summary>
    /// Crea un error de recurso inexistente.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Error clasificado como no encontrado.</returns>
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    /// <summary>
    /// Crea un error de conflicto con el estado actual del recurso.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Error clasificado como conflicto.</returns>
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    /// <summary>
    /// Crea un error por incumplimiento de una regla de negocio.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Error clasificado como regla de negocio.</returns>
    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);

    /// <summary>
    /// Crea un error técnico con mensaje genérico por defecto.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público; por defecto, el mensaje genérico.</param>
    /// <returns>Error clasificado como falla técnica.</returns>
    public static Error Failure(string code, string message = GenericFailureMessage) => new(code, message, ErrorType.Failure);

    /// <summary>
    /// Crea el error público de autenticación sin revelar cuál credencial fue rechazada.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público de rechazo.</param>
    /// <returns>Error clasificado como no autorizado.</returns>
    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);

    /// <summary>
    /// Crea un error de permisos insuficientes.
    /// </summary>
    /// <param name="code">Código estable del error.</param>
    /// <param name="message">Mensaje público.</param>
    /// <returns>Error clasificado como prohibido.</returns>
    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
}
