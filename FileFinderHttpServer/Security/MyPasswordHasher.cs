using System.Security.Cryptography;

namespace FileFinderHttpServer.Security;

public static class MyPasswordHasher
{
    private const int SaltSize = 16; 
    private const int KeySize = 32; 
    private const int Iterations = 10000;
    private static readonly HashAlgorithmName Algo = HashAlgorithmName.SHA256;
    private const char Sep = ';';

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algo, KeySize);
        return string.Join(Sep, Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public static bool Validate(string stored, string password)
    {
        var parts = stored.Split(Sep);
        if (parts.Length != 2) return false;
        var salt = Convert.FromBase64String(parts[0]);
        var hash = Convert.FromBase64String(parts[1]);
        var test = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algo, KeySize);
        return CryptographicOperations.FixedTimeEquals(hash, test);
    }
}

