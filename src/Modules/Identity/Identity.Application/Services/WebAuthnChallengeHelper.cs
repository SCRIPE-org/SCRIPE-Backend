using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Cached WebAuthn challenge representation for low-latency zero-padding mismatch handshakes.
/// </summary>
public sealed record CachedWebAuthnChallenge(
    Guid? AdminId,
    byte[] ChallengeBytes,
    string CeremonyType,
    DateTime ExpiresAt,
    Guid? ChallengeId = null
);

/// <summary>
/// Helper class for parsing WebAuthn challenge values and detecting devices.
/// </summary>
public static class WebAuthnChallengeHelper
{
    /// <summary>
    /// Safely decodes Base64Url or standard Base64 string into byte array.
    /// Handles missing padding and URL-safe characters ('-' and '_').
    /// </summary>
    public static byte[] FromBase64Url(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Array.Empty<byte>();

        try
        {
            var s = input.Trim().Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2:
                    s += "==";
                    break;
                case 3:
                    s += "=";
                    break;
            }
            return Convert.FromBase64String(s);
        }
        catch (FormatException)
        {
            return Array.Empty<byte>();
        }
    }

    /// <summary>
    /// Encodes byte array into RFC 4648 §5 unpadded Base64Url string.
    /// </summary>
    public static string ToBase64Url(byte[] data)
    {
        if (data == null || data.Length == 0)
            return string.Empty;

        return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>
    /// Extracts the raw challenge property from ClientDataJson string.
    /// </summary>
    public static string? GetRawChallengeFromClientDataJson(
        string clientDataJsonBase64,
        ILogger? logger = null
    )
    {
        try
        {
            var clientDataJsonBytes = FromBase64Url(clientDataJsonBase64);
            if (clientDataJsonBytes.Length == 0)
                return null;

            using var doc = System.Text.Json.JsonDocument.Parse(clientDataJsonBytes);
            if (doc.RootElement.TryGetProperty("challenge", out var challengeProp))
            {
                return challengeProp.GetString();
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Failed to parse challenge from ClientDataJsonBase64");
        }
        return null;
    }

    /// <summary>
    /// Normalizes raw challenge into b64Url and padded Base64 variations for resilient cache/repo lookups.
    /// </summary>
    public static (string b64Url, string padded, string raw) NormalizeChallengeVariations(
        string? rawChallenge
    )
    {
        if (string.IsNullOrWhiteSpace(rawChallenge))
            return (string.Empty, string.Empty, string.Empty);

        var raw = rawChallenge.Trim();
        var b64Url = raw.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var padded = b64Url.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return (b64Url, padded, raw);
    }

    /// <summary>
    /// Extracts the base64 challenge from ClientDataJson string (legacy padded helper).
    /// </summary>
    public static string? GetChallengeFromClientDataJson(
        string clientDataJsonBase64,
        ILogger? logger = null
    )
    {
        try
        {
            var clientDataJsonBytes = FromBase64Url(clientDataJsonBase64);
            if (clientDataJsonBytes.Length == 0)
                return null;

            using var doc = System.Text.Json.JsonDocument.Parse(clientDataJsonBytes);
            if (doc.RootElement.TryGetProperty("challenge", out var challengeProp))
            {
                var challengeBase64Url = challengeProp.GetString();
                if (!string.IsNullOrEmpty(challengeBase64Url))
                {
                    string base64 = challengeBase64Url.Replace('-', '+').Replace('_', '/');
                    switch (base64.Length % 4)
                    {
                        case 0:
                            break;
                        case 2:
                            base64 += "==";
                            break;
                        case 3:
                            base64 += "=";
                            break;
                    }
                    return base64;
                }
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Failed to parse challenge from ClientDataJsonBase64");
        }
        return null;
    }

    /// <summary>
    /// Detects user-friendly hardware / authenticator model based on AAGUID and device name hints.
    /// </summary>
    public static string DetectModelName(string? aaguid, string? deviceName)
    {
        if (!string.IsNullOrEmpty(aaguid))
        {
            var norm = aaguid.ToLowerInvariant();
            if (norm == "00000000-0000-0000-0000-000000000000")
                return "Platform Authenticator (System / Hello / Touch ID)";
            if (norm.Contains("6028b012-b13a-49b0-912b-ee0276ee14fb"))
                return "Apple Touch ID / Face ID";
            if (norm.StartsWith("dd482d9f") || norm.StartsWith("9f4277e0"))
                return "Apple iCloud Keychain";
            if (norm.Contains("08987058-cadc-4b81-b6e1-30de50dcbe96"))
                return "Windows Hello";
            if (norm.Contains("cb94e2b3-a439-458b-944c-3532f814b60e"))
                return "YubiKey 5 Series";
            if (norm.Contains("ee882879-7216-4633-9ac5-4c407704f8dd"))
                return "YubiKey 5 NFC";
            if (norm.Contains("b93d3d33-d08d-484b-a2ea-77f9d0e30f38"))
                return "Google Titan Security Key";
            if (norm.Contains("ea9b8d66-4d01-1d21-3ce4-b6b48cb575d4"))
                return "Google Password Manager";
        }

        if (!string.IsNullOrEmpty(deviceName))
        {
            var lower = deviceName.ToLowerInvariant();
            if (lower.Contains("yubikey"))
                return "YubiKey Hardware Token";
            if (lower.Contains("titan"))
                return "Google Titan Security Key";
            if (lower.Contains("touch id") || lower.Contains("macbook"))
                return "Apple Touch ID";
            if (lower.Contains("windows hello") || lower.Contains("surface"))
                return "Windows Hello";
            if (lower.Contains("iphone") || lower.Contains("ipad"))
                return "Apple Device Passkey";
            if (lower.Contains("android") || lower.Contains("pixel") || lower.Contains("samsung"))
                return "Android Passkey";
        }

        return "FIDO2 Authenticator";
    }
}
