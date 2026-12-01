namespace SIR.SharedKernel.Results;

public static class ErrorCodes
{
    public const string InvalidHeader = "E-PLT-0001";

    public const string InvalidField = "E-PLT-0002";

    public const string BadRequest = "E-PLT-0003";

    public const string Unauthorized = "E-PLT-0401";

    public const string Forbidden = "E-PLT-0403";

    public const string InternalError = "E-PLT-0500";

    public const string DependencyUnavailable = "E-PLT-0503";

    public const string DependencyTimeout = "E-PLT-0504";

    /// <summary>
    /// Construye el código de recurso inexistente de un microservicio.
    /// </summary>
    /// <param name="scope">Ámbito del microservicio, por ejemplo CER.</param>
    /// <returns>Código con formato E-&lt;ÁMBITO&gt;-0404.</returns>
    public static string NotFound(string scope) => $"E-{scope}-0404";

    /// <summary>
    /// Construye el código de un error informado por un procedimiento almacenado, conservando su número.
    /// </summary>
    /// <param name="scope">Ámbito del microservicio.</param>
    /// <param name="code">Código devuelto por el procedimiento almacenado.</param>
    /// <returns>Código con formato E-&lt;ÁMBITO&gt;-SP&lt;código&gt;.</returns>
    public static string StoredProcedure(string scope, int code) => $"E-{scope}-SP{code}";

    /// <summary>
    /// Indica si el código cumple el formato del estándar (severidad y ámbito).
    /// </summary>
    /// <param name="code">Código que se desea comprobar.</param>
    /// <returns>Verdadero cuando el código tiene el formato esperado.</returns>
    public static bool IsValid(string? code) =>
        code is { Length: > 6 } && code[0] is 'E' or 'W' or 'I' && code[1] == '-';
}
