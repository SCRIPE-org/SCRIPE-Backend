using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Abstractions;

/// <summary>
/// Cryptographic opaque token generation, SHA-256 cache-key derivation, and
/// constant-time string equality helpers shared across external federation flows.
/// </summary>
public static class ExternalAuthTokenHash
{
    /// <summary>Generates a 256-bit cryptographically random URL-safe token.</summary>
    public static string NewToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    /// <summary>Computes the lowercase hex SHA-256 digest of <paramref name="rawToken"/>.</summary>
    public static string Hash(string rawToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(rawToken);
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(digest);
    }

    /// <summary>
    /// Constant-time UTF-8 comparison using <see cref="CryptographicOperations.FixedTimeEquals"/>.
    /// </summary>
    public static bool FixedTimeEquals(string? expected, string? actual)
    {
        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(actual))
            return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(actual);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
