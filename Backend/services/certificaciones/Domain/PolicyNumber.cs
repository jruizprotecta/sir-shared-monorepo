using SIR.SharedKernel.Results;

namespace SIR.Certificaciones.Domain;

public sealed record PolicyNumber
{
    public string Value { get; }

    private PolicyNumber(string normalizedValue) => Value = normalizedValue;

    /// <summary>
    /// Valida el número de póliza (1 a 10 dígitos ASCII) y lo normaliza completando con ceros a la izquierda.
    /// </summary>
    /// <param name="value">Número de póliza recibido.</param>
    /// <returns>Número de póliza normalizado o error de validación.</returns>
    public static Result<PolicyNumber> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 10 || !value.All(char.IsAsciiDigit))
            return CertificateErrors.InvalidPolicyNumber;
        return Result.Success(new PolicyNumber(value.PadLeft(10, '0')));
    }

    /// <summary>
    /// Devuelve el número de póliza normalizado a diez dígitos.
    /// </summary>
    /// <returns>Cadena de diez dígitos.</returns>
    public override string ToString() => Value;
}
