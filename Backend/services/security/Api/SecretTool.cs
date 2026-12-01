using SIR.Security.Infrastructure.Crypto;

namespace SIR.Security.Api;

internal static class SecretTool
{

    /// <summary>
    /// Genera el material derivado e imprime la instrucción SQL de alta.
    /// </summary>
    /// <param name="args">Argumentos: hash-secret y, opcionalmente, el secreto.</param>
    public static void Run(string[] args)
    {
        var secret = args.Length > 1 ? args[1] : Pbkdf2.GenerateSecret();
        var salt = Pbkdf2.GenerateSalt();
        var hash = Pbkdf2.Hash(secret, salt, Pbkdf2.DefaultIterations);

        var escapedHint = Pbkdf2.Hint(secret).Replace("'", "''", StringComparison.Ordinal);

        Console.WriteLine($"Secreto (entregar por canal seguro): {secret}");
        Console.WriteLine();
        Console.WriteLine("EXEC dbo.sp_create_api_client_secret");
        Console.WriteLine("     @client_id       = '<client_id>',");
        Console.WriteLine($"     @secret_hash     = 0x{Convert.ToHexString(hash)},");
        Console.WriteLine($"     @secret_salt     = 0x{Convert.ToHexString(salt)},");
        Console.WriteLine($"     @hash_iterations = {Pbkdf2.DefaultIterations},");
        Console.WriteLine($"     @secret_hint     = '{escapedHint}',");
        Console.WriteLine("     @expires_at      = NULL,");
        Console.WriteLine("     @created_by      = '<usuario>',");
        Console.WriteLine("     @secret_id       = @secret_id OUTPUT,");
        Console.WriteLine("     @status          = @status    OUTPUT;");
    }
}
