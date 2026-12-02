using System.Security.Cryptography;
using System.Text;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Shared primitives for opaque, single-use server-side handles (state tickets, 2FA pending tickets).
/// </summary>
internal static class OpaqueTokenHelper
{
    /// <summary>Creates a 32-byte random base64url token.</summary>
    internal static string NewToken() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>SHA-256 hex digest used as the cache key so raw tokens are never stored.</summary>
    internal static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
