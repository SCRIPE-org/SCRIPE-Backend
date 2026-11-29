using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Abstractions;

/// <summary>
/// Cryptographic opaque token generation, SHA-256 cache-key derivation, and
/// constant-time string equality helpers shared across external federation flows.
/// </summary>
public static class ExternalAuthTokenHash
{
    /// <summary>Expected character length of a base64url-encoded 256-bit digest or nonce.</summary>
    public const int Base64UrlSha256Length = 43;

    /// <summary>Generates a 256-bit cryptographically random URL-safe token.</summary>
    public static string NewToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return EncodeBase64Url(bytes);
    }

    /// <summary>Computes the lowercase hex SHA-256 digest of <paramref name="rawToken"/>.</summary>
    public static string Hash(string rawToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(rawToken);
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(digest);
    }

    /// <summary>
    /// Computes the 43-character base64url-encoded SHA-256 digest of UTF-8 bytes of
    /// <paramref name="rawToken"/>, matching Node <c>createHash("sha256").update(nonce, "utf8").digest("base64url")</c>.
    /// </summary>
    public static string HashBase64Url(string rawToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(rawToken);
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return EncodeBase64Url(digest);
    }

    /// <summary>
    /// Validates that <paramref name="value"/> matches a 43-character unpadded base64url SHA-256 digest
    /// (<c>^[A-Za-z0-9_-]{43}$</c>).
    /// </summary>
    public static bool IsValidSha256Base64Url(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length != Base64UrlSha256Length)
            return false;

        foreach (var ch in value)
        {
            var isValidChar =
                (ch >= 'A' && ch <= 'Z')
                || (ch >= 'a' && ch <= 'z')
                || (ch >= '0' && ch <= '9')
                || ch == '-'
                || ch == '_';
            if (!isValidChar)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Constant-time verification that <paramref name="presentedNonce"/> hashes via SHA-256 base64url
    /// to <paramref name="expectedHash"/>.
    /// </summary>
    public static bool VerifyBindingHash(string? expectedHash, string? presentedNonce)
    {
        if (!IsValidSha256Base64Url(expectedHash) || string.IsNullOrWhiteSpace(presentedNonce))
            return false;

        var normalizedNonce = presentedNonce.Trim();
        if (normalizedNonce.Length is < 16 or > 256)
            return false;

        return FixedTimeEquals(expectedHash, HashBase64Url(normalizedNonce));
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

    private static string EncodeBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
