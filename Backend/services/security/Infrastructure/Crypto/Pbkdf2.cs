using System.Security.Cryptography;
using System.Text;
using SIR.Security.Application.Domain;
using SIR.Security.Application.Ports;

namespace SIR.Security.Infrastructure.Crypto;

public static class Pbkdf2
{
    public const string AlgorithmName = "PBKDF2-SHA256";

    public const int SaltSizeBytes = 16;

    public const int HashSizeBytes = 32;

    public const int DefaultIterations = 600_000;

    /// <summary>
    /// Deriva un secreto UTF-8 utilizando SHA256, salt e iteraciones explícitas.
    /// </summary>
    /// <param name="secret">Secreto no vacío que se desea derivar.</param>
    /// <param name="salt">Salt no vacía generada para este secreto.</param>
    /// <param name="iterations">Número positivo de iteraciones de derivación.</param>
    /// <returns>Hash de treinta y dos bytes.</returns>
    public static byte[] Hash(string secret, byte[] salt, int iterations)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        if (salt is not { Length: > 0 }) throw new ArgumentException("La salt es obligatoria.", nameof(salt));
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        return Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(secret), salt, iterations, HashAlgorithmName.SHA256, HashSizeBytes);
    }

    /// <summary>
    /// Compara en tiempo constante la derivación del secreto con el hash esperado.
    /// </summary>
    /// <param name="secret">Secreto que se desea comprobar.</param>
    /// <param name="salt">Salt utilizada para generar el hash esperado.</param>
    /// <param name="iterations">Iteraciones utilizadas para generar el hash esperado.</param>
    /// <param name="expectedHash">Hash contra el que se realiza la comparación.</param>
    /// <returns>Verdadero si ambos hashes coinciden.</returns>
    public static bool Verify(string secret, byte[] salt, int iterations, byte[] expectedHash) =>
        expectedHash is { Length: > 0 } && !string.IsNullOrEmpty(secret)
        && CryptographicOperations.FixedTimeEquals(Hash(secret, salt, iterations), expectedHash);

    /// <summary>
    /// Genera dieciséis bytes aleatorios para derivar un nuevo secreto.
    /// </summary>
    /// <returns>Salt aleatoria.</returns>
    public static byte[] GenerateSalt() => RandomNumberGenerator.GetBytes(SaltSizeBytes);

    /// <summary>
    /// Genera un secreto aleatorio de 32 bytes en Base64Url para el alta de un cliente.
    /// </summary>
    /// <returns>Secreto en claro que se entrega por canal seguro.</returns>
    public static string GenerateSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(HashSizeBytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// Obtiene los últimos cuatro caracteres (SECRET_HINT), solo para identificar el secreto.
    /// </summary>
    /// <param name="secret">Secreto en claro.</param>
    /// <returns>Pista del secreto.</returns>
    public static string Hint(string secret) => secret.Length < 4 ? secret : secret[^4..];
}

internal sealed class Pbkdf2SecretHasher : ISecretHasher
{

    /// <summary>
    /// Compara el secreto recibido con el hash, salt e iteraciones del cliente.
    /// </summary>
    /// <param name="secret">Secreto recibido en la petición.</param>
    /// <param name="stored">Material derivado vigente del cliente.</param>
    /// <returns>Verdadero cuando coincide el secreto.</returns>
    public bool Verify(string secret, ClientSecret stored) =>
        stored.Iterations > 0 && stored.Salt.Length > 0 && Pbkdf2.Verify(secret, stored.Salt, stored.Iterations, stored.Hash);
}
