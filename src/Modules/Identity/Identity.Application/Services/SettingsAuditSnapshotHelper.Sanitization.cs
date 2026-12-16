using System.Text.Json;
using System.Text.Json.Nodes;

namespace Identity.Application.Services;

internal static partial class SettingsAuditSnapshotHelper
{
    private static readonly HashSet<string> AllowedNonSecretKeys = new(StringComparer.Ordinal)
    {
        // Non-secret password & MFA policy configuration fields on TenantSettings
        "passwordminlength",
        "passwordrequireuppercase",
        "passwordrequirelowercase",
        "passwordrequirenumber",
        "passwordrequirespecial",
        "passwordhistorycount",
        "checkbreachedpasswords",
        "passwordexpirydays",
        "require2fa",
        // Canonical auth-page route slugs & UI branding containers (TenantSettings.AuthPagesBrandingJson)
        "forgotpassword",
        "resetpassword",
        "forcechangepassword",
        "changepassword",
        "verify2fa",
        "verifytwofactor",
        "twofactor",
        "twofactorauth",
        "twofactorprompt",
        "setup2fa",
    };

    private static readonly HashSet<string> ExplicitSecretContainerKeys = new(
        StringComparer.Ordinal
    )
    {
        "secrets",
        "credentials",
        "backupcodes",
        "backupcodesjson",
        "recoverycodes",
        "oauthsecrets",
        "apikeys",
    };

    private static readonly string[] UiCopySuffixes =
    [
        "label",
        "placeholder",
        "headline",
        "subtitle",
        "title",
        "description",
        "message",
        "text",
        "buttontext",
        "button",
        "cta",
        "hint",
        "helptext",
        "url",
        "route",
        "slug",
    ];

    private static readonly string[] StrongSecretSubstrings =
    [
        "secret",
        "apikey",
        "privatekey",
        "signingkey",
        "encryptionkey",
        "masterkey",
        "secretkey",
        "connectionstring",
        "backupcode",
        "recoverycode",
        "passphrase",
        "credential",
        "accesstoken",
        "refreshtoken",
        "idtoken",
        "csrftoken",
        "antiforgerytoken",
        "bearertoken",
        "apitoken",
        "authtoken",
        "passwordhash",
        "salt",
    ];

    /// <summary>
    /// Recursively scrubs sensitive JSON keys inside an optional raw JSON string without mutating non-sensitive fields.
    /// </summary>
    public static string? SanitizeRawJsonString(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return rawJson;
        }

        try
        {
            var node = ParseJsonNodeLastWins(rawJson);
            if (node is null)
            {
                return null;
            }

            SanitizeJsonNodeInPlace(node);
            return node.ToJsonString(SerializerOptions);
        }
        catch (JsonException)
        {
            return rawJson;
        }
    }

    private static JsonNode? ParseAndSanitizeJsonNode(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return null;
        }

        try
        {
            var parsed = ParseJsonNodeLastWins(rawJson);
            if (parsed is not null)
            {
                SanitizeJsonNodeInPlace(parsed);
            }
            return parsed;
        }
        catch (JsonException)
        {
            return JsonValue.Create(rawJson);
        }
    }

    private static string? SerializeExtractedField(JsonNode? fieldNode) =>
        fieldNode is null ? null : fieldNode.ToJsonString(SerializerOptions);

    private static void SanitizeJsonNodeInPlace(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            var keys = obj.Select(kv => kv.Key).ToList();
            foreach (var key in keys)
            {
                var child = obj[key];
                if (child is null)
                {
                    continue;
                }

                // Recurse into non-secret nested objects/arrays so route containers (e.g. AuthPagesBrandingJson
                // "pages": { "forgot-password": { ... }, "reset-password": { ... } }) stay intact.
                if (child is JsonObject or JsonArray)
                {
                    if (ExplicitSecretContainerKeys.Contains(NormalizeCompactKey(key)))
                    {
                        obj[key] = JsonValue.Create(RedactedPlaceholder);
                        continue;
                    }

                    SanitizeJsonNodeInPlace(child);
                    continue;
                }

                if (IsSensitiveKey(key))
                {
                    obj[key] = JsonValue.Create(RedactedPlaceholder);
                }
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                if (item is not null)
                {
                    SanitizeJsonNodeInPlace(item);
                }
            }
        }
    }

    private static bool IsSensitiveKey(string key)
    {
        var compact = NormalizeCompactKey(key);
        if (compact.Length == 0 || AllowedNonSecretKeys.Contains(compact))
        {
            return false;
        }

        if (StrongSecretSubstrings.Any(s => compact.Contains(s, StringComparison.Ordinal)))
        {
            return true;
        }

        if (compact is "authorization" or "authorizationheader" or "authorizationtoken")
        {
            return true;
        }

        if (UiCopySuffixes.Any(s => compact.EndsWith(s, StringComparison.Ordinal)))
        {
            return false;
        }

        if (
            compact == "password"
            || compact.EndsWith("password", StringComparison.Ordinal)
            || compact.StartsWith("password", StringComparison.Ordinal)
        )
        {
            return true;
        }

        return compact == "token"
            || (
                compact.EndsWith("token", StringComparison.Ordinal)
                && !compact.Contains("design", StringComparison.Ordinal)
                && !compact.Contains("theme", StringComparison.Ordinal)
                && !compact.Contains("color", StringComparison.Ordinal)
            );
    }

    private static string NormalizeCompactKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[key.Length];
        var idx = 0;
        foreach (var ch in key)
        {
            if (char.IsLetterOrDigit(ch))
            {
                buffer[idx++] = char.ToLowerInvariant(ch);
            }
        }

        return new string(buffer[..idx]);
    }

    private static bool IsScalarOrNullableScalar(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying.IsPrimitive
            || underlying.IsEnum
            || underlying == typeof(string)
            || underlying == typeof(Guid)
            || underlying == typeof(decimal)
            || underlying == typeof(DateTime)
            || underlying == typeof(DateTimeOffset);
    }

    private static JsonNode? ParseJsonNodeLastWins(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        return ConvertElementToJsonNode(doc.RootElement);
    }

    private static JsonNode? ConvertElementToJsonNode(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => BuildObjectLastWins(element),
            JsonValueKind.Array => BuildArray(element),
            JsonValueKind.Null => null,
            _ => JsonNode.Parse(element.GetRawText()),
        };

    private static JsonObject BuildObjectLastWins(JsonElement element)
    {
        var obj = new JsonObject();
        foreach (var prop in element.EnumerateObject())
        {
            obj[prop.Name] = ConvertElementToJsonNode(prop.Value);
        }

        return obj;
    }

    private static JsonArray BuildArray(JsonElement element)
    {
        var arr = new JsonArray();
        foreach (var item in element.EnumerateArray())
        {
            arr.Add(ConvertElementToJsonNode(item));
        }

        return arr;
    }
}
