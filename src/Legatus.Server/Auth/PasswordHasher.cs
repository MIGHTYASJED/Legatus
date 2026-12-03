using System.Security.Cryptography;

namespace Legatus.Server.Auth;

/// <summary>
/// Hashes passwords with PBKDF2 (SHA-256, 100,000 rounds, random salt).
/// Stored format: pbkdf2$100000$&lt;salt base64&gt;$&lt;hash base64&gt;
/// </summary>
public sealed class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string stored)
    {
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2" || !int.TryParse(parts[1], out int iterations))
        {
            return false;
        }

        byte[] salt = Convert.FromBase64String(parts[2]);
        byte[] expected = Convert.FromBase64String(parts[3]);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Compares in constant time so the answer can't be guessed from timing.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
