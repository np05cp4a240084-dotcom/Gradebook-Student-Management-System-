using System.Security.Cryptography;

namespace Gradebook.Core.Security;

/// <summary>PBKDF2-HMAC-SHA256 with a random salt. Stored as "pbkdf2-sha256$iterations$salt$hash".</summary>
public static class PasswordHasher
{
    public const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    // Task.Run keeps the slow hashing off the UI thread.
    public static Task<string> HashAsync(string secret) => Task.Run(() => Hash(secret));

    public static Task<bool> VerifyAsync(string secret, string stored) => Task.Run(() => Verify(secret, stored));

    private static string Hash(string secret)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(secret, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"pbkdf2-sha256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool Verify(string secret, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations)) return false;

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(secret, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        // Takes the same time wherever the first difference is, so it leaks nothing.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
