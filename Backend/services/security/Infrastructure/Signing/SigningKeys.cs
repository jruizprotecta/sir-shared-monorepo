using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.IdentityModel.Tokens;
using SIR.Security.Application.Ports;

namespace SIR.Security.Infrastructure.Signing;

public sealed class SigningOptions
{
    public string Source { get; set; } = "Certificate";

    public CertificateReference Certificate { get; set; } = new();

    public List<CertificateReference> ValidationCertificates { get; set; } = [];
}

public sealed class CertificateReference
{
    public string Thumbprint { get; set; } = "";

    public string StoreName { get; set; } = "My";

    public string StoreLocation { get; set; } = "LocalMachine";

    public string? KeyId { get; set; }
}

internal interface ISigningKeyStore
{
    RsaSecurityKey Active { get; }

    IReadOnlyList<RsaSecurityKey> All { get; }
}

internal sealed class CertificateSigningKeyStore : ISigningKeyStore
{

    /// <summary>
    /// Carga el certificado de firma y los de validación.
    /// </summary>
    /// <param name="options">Referencias a los certificados.</param>
    public CertificateSigningKeyStore(SigningOptions options)
    {
        Active = Load(options.Certificate, requirePrivateKey: true);
        var all = new List<RsaSecurityKey> { Active };
        foreach (var reference in options.ValidationCertificates.Where(c => !string.IsNullOrWhiteSpace(c.Thumbprint)))
        {
            var key = Load(reference, requirePrivateKey: false);
            if (all.All(k => k.KeyId != key.KeyId)) all.Add(key);
        }
        All = all;
    }

    public RsaSecurityKey Active { get; }

    public IReadOnlyList<RsaSecurityKey> All { get; }

    /// <summary>
    /// Obtiene la clave RSA de un certificado.
    /// </summary>
    /// <param name="reference">Ubicación del certificado.</param>
    /// <param name="requirePrivateKey">Exige la clave privada.</param>
    /// <returns>Clave RSA con su kid.</returns>
    private static RsaSecurityKey Load(CertificateReference reference, bool requirePrivateKey)
    {
        if (string.IsNullOrWhiteSpace(reference.Thumbprint))
            throw new InvalidOperationException(
                "Falta SecurityApi:Signing:Certificate:Thumbprint (o use Source=Ephemeral fuera de Production).");
        if (!Enum.TryParse<StoreName>(reference.StoreName, true, out var storeName)
            || !Enum.TryParse<StoreLocation>(reference.StoreLocation, true, out var storeLocation))
            throw new InvalidOperationException($"Almacén de certificados no válido para {reference.Thumbprint}.");

        var thumbprint = reference.Thumbprint.Replace(" ", "", StringComparison.Ordinal);
        using var store = new X509Store(storeName, storeLocation);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        using var certificate = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false)
            .OfType<X509Certificate2>().SingleOrDefault()
            ?? throw new InvalidOperationException($"No se encontró el certificado de firma JWT {thumbprint}.");

        if (requirePrivateKey)
        {
            var now = DateTime.UtcNow;
            if (now < certificate.NotBefore.ToUniversalTime() || now > certificate.NotAfter.ToUniversalTime())
                throw new InvalidOperationException(
                    $"El certificado de firma JWT {thumbprint} no está vigente ({certificate.NotBefore:u} - {certificate.NotAfter:u}).");
        }

        var rsa = requirePrivateKey
            ? certificate.GetRSAPrivateKey()
                ?? throw new InvalidOperationException($"El certificado {thumbprint} no tiene clave privada RSA.")
            : certificate.GetRSAPublicKey()
                ?? throw new InvalidOperationException($"El certificado {thumbprint} no tiene clave RSA.");
        if (rsa.KeySize < 2048)
        {
            rsa.Dispose();
            throw new InvalidOperationException($"El certificado de firma JWT {thumbprint} requiere una clave RSA de al menos 2048 bits.");
        }
        var keyId = string.IsNullOrWhiteSpace(reference.KeyId) ? certificate.Thumbprint : reference.KeyId;
        return new RsaSecurityKey(rsa) { KeyId = keyId };
    }
}

internal sealed class EphemeralSigningKeyStore : ISigningKeyStore, IDisposable
{
    private readonly RSA rsa = RSA.Create(2048);

    /// <summary>
    /// Crea una clave con identificador único que cambia al reiniciar el emisor.
    /// </summary>
    public EphemeralSigningKeyStore()
    {
        Active = new RsaSecurityKey(rsa) { KeyId = $"sir-dev-{Guid.NewGuid():N}" };
        All = [Active];
    }

    public RsaSecurityKey Active { get; }

    public IReadOnlyList<RsaSecurityKey> All { get; }

    /// <summary>
    /// Libera el material criptográfico cuando termina el servicio.
    /// </summary>
    public void Dispose() => rsa.Dispose();
}

internal sealed class PublicKeySet(ISigningKeyStore keys) : IPublicKeySet
{

    /// <summary>
    /// Exporta módulo y exponente RSA de cada clave publicada, sin material privado.
    /// </summary>
    /// <returns>Claves públicas en formato JWK.</returns>
    public IReadOnlyList<PublicSigningKey> GetPublicKeys() =>
        keys.All.Select(key =>
        {
            var parameters = key.Rsa.ExportParameters(includePrivateParameters: false);
            return new PublicSigningKey(
                key.KeyId!, Base64UrlEncoder.Encode(parameters.Modulus), Base64UrlEncoder.Encode(parameters.Exponent));
        }).ToList();
}
