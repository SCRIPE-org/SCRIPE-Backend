using Identity.Application.Services;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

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
    /// Extracts the origin claim from a base64/base64url-encoded clientDataJSON payload.
    /// </summary>
    public static string? GetOriginFromClientDataJson(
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
            if (doc.RootElement.TryGetProperty("origin", out var originProp))
                return originProp.GetString();
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Failed to parse origin from ClientDataJsonBase64");
        }

        return null;
    }

    /// <summary>
    /// Splits a stored comma-separated transport string into normalized WebAuthn transport names.
    /// </summary>
    public static IReadOnlyList<string>? ParseTransportsCsv(string? transports)
    {
        if (string.IsNullOrWhiteSpace(transports))
            return null;

        var items = transports
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return items.Count > 0 ? items : null;
    }

    /// <summary>
    /// Normalizes a client or authenticator transport list into a deterministic comma-separated string.
    /// </summary>
    public static string? SerializeTransports(IEnumerable<string>? transports)
    {
        if (transports is null)
            return null;

        var normalized = transports
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return normalized.Length > 0 ? string.Join(",", normalized) : null;
    }

    /// <summary>
    /// Detects user-friendly hardware / authenticator model based on AAGUID while respecting
    /// browser privacy all-zero AAGUID semantics honestly.
    /// </summary>
    public static string DetectModelName(string? aaguid, string? deviceName)
    {
        var resolved = PasskeyAaguidCatalog.ResolveVendorName(aaguid);
        if (!string.IsNullOrWhiteSpace(resolved))
            return resolved;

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
