using System.Security.Cryptography;
using System.Text;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// BCrypt password hasher using a versioned SHA-256 Base64 pre-hash (<c>$s2$</c>) to prevent
/// silent 72-byte / NUL-byte truncation while retaining full verification compatibility
/// with legacy <c>$2a$</c>/<c>$2b$</c>/<c>$2y$</c> hashes.
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;
    private const string PreHashPrefix = "$s2$";

    /// <inheritdoc />
    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var digest = PreHash(password);
        return string.Concat(PreHashPrefix, BCrypt.Net.BCrypt.HashPassword(digest, WorkFactor));
    }

    /// <inheritdoc />
    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
        {
            return false;
        }

        try
        {
            if (hash.StartsWith(PreHashPrefix, StringComparison.Ordinal))
            {
                var innerHash = hash[PreHashPrefix.Length..];
                return BCrypt.Net.BCrypt.Verify(PreHash(password), innerHash);
            }

            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }

    private static string PreHash(string password)
    {
        var bytes = Encoding.UTF8.GetBytes(password);
        var sha256 = SHA256.HashData(bytes);
        return Convert.ToBase64String(sha256);
    }
}
