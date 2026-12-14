using System.Text.Json;
using System.Text.Json.Nodes;

namespace Identity.Application.Services;

internal static partial class SettingsAuditSnapshotHelper
{
    private static readonly string[] SensitiveKeySubstrings =
    [
        "password",
        "passphrase",
        "secret",
        "apikey",
        "api_key",
        "clientsecret",
        "client_secret",
        "privatekey",
        "private_key",
        "signingkey",
        "signing_key",
        "webhooksecret",
        "webhook_secret",
        "connectionstring",
        "connection_string",
        "backupcode",
        "twofactor",
        "authorization",
        "credential",
        "accesstoken",
        "access_token",
        "refreshtoken",
        "refresh_token",
        "idtoken",
        "id_token",
        "bearer",
        "encryptionkey",
        "encryption_key",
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
            var node = JsonNode.Parse(rawJson);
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
            var parsed = JsonNode.Parse(rawJson);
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
                if (IsSensitiveKey(key))
                {
                    obj[key] = JsonValue.Create(RedactedPlaceholder);
                    continue;
                }

                var child = obj[key];
                if (child is not null)
                {
                    SanitizeJsonNodeInPlace(child);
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
        var normalized = key.Trim().ToLowerInvariant();
        if (normalized.Length == 0)
        {
            return false;
        }

        // Preserve non-secret password policy configuration counters/flags on TenantSettings.
        if (
            normalized
            is "passwordminlength"
                or "passwordrequireuppercase"
                or "passwordrequirelowercase"
                or "passwordrequirenumber"
                or "passwordrequirespecial"
                or "passwordhistorycount"
                or "checkbreachedpasswords"
                or "passwordexpirydays"
        )
        {
            return false;
        }

        return SensitiveKeySubstrings.Any(s => normalized.Contains(s, StringComparison.Ordinal));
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
}
