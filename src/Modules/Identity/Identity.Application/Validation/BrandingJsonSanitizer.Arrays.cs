using System.Text.Json;

namespace Identity.Application.Validation;

/// <summary>
/// String-array and object-array sanitization helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Validates and canonicalizes a JSON string-array allowlist payload
    /// (e.g., <c>AllowedLayoutsJson</c>, <c>AllowedAdminSettingsJson</c>).
    /// </summary>
    public static SanitizationResult ValidateAndSanitizeStringArrayJson(
        string? json,
        string fieldName,
        int maxLength = 5000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SanitizationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new SanitizationResult(
                false,
                null,
                $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 8,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} must be a JSON array of identifiers."
                );
            }

            var items = doc.RootElement.EnumerateArray().ToList();
            if (!TryValidateIdentifierItems(items, fieldName, out var itemError))
            {
                return new SanitizationResult(false, null, itemError);
            }

            var serialized = JsonSerializer.Serialize(doc.RootElement);
            if (serialized.Length > maxLength)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
                );
            }

            return new SanitizationResult(true, serialized, null);
        }
        catch (JsonException)
        {
            return new SanitizationResult(false, null, $"{fieldName} is not valid JSON.");
        }
    }

    /// <summary>
    /// Validates and canonicalizes <c>AllowedAdminSettingsJson</c>, accepting both the canonical
    /// identifier string array (<c>["colors","fontFamily"]</c>) and the documented object form
    /// (<c>{"allowedPaths":["colors","fontFamily"]}</c>).
    /// </summary>
    public static SanitizationResult ValidateAndSanitizeAllowedAdminSettingsJson(
        string? json,
        string fieldName,
        int maxLength = 5000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SanitizationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new SanitizationResult(
                false,
                null,
                $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 8,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            JsonElement arrayElement;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                arrayElement = doc.RootElement;
            }
            else if (
                doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("allowedPaths", out var allowedPaths)
                && allowedPaths.ValueKind == JsonValueKind.Array
            )
            {
                var propCount = 0;
                foreach (var _ in doc.RootElement.EnumerateObject())
                {
                    propCount++;
                }

                if (propCount != 1)
                {
                    return new SanitizationResult(
                        false,
                        null,
                        $"{fieldName} object format may only contain the allowedPaths property."
                    );
                }

                arrayElement = allowedPaths;
            }
            else
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} must be a JSON array of identifiers or an allowedPaths object."
                );
            }

            var items = arrayElement.EnumerateArray().ToList();
            if (!TryValidateIdentifierItems(items, fieldName, out var itemError))
            {
                return new SanitizationResult(false, null, itemError);
            }

            var serialized = JsonSerializer.Serialize(doc.RootElement);
            if (serialized.Length > maxLength)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
                );
            }

            return new SanitizationResult(true, serialized, null);
        }
        catch (JsonException)
        {
            return new SanitizationResult(false, null, $"{fieldName} is not valid JSON.");
        }
    }

    private static bool TryValidateIdentifierItems(
        List<JsonElement> items,
        string fieldName,
        out string? errorMessage
    )
    {
        errorMessage = null;
        if (items.Count > MaxContainerEntries)
        {
            errorMessage = $"{fieldName} exceeds the maximum of {MaxContainerEntries} entries.";
            return false;
        }

        foreach (var item in items)
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                errorMessage = $"{fieldName} entries must be non-empty identifier strings.";
                return false;
            }

            var token = item.GetString();
            if (
                string.IsNullOrWhiteSpace(token)
                || ProhibitedKeys.Contains(token)
                || !SafeIdentifierRegex.IsMatch(token)
            )
            {
                errorMessage = $"{fieldName} contains an invalid identifier '{token}'.";
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Validates and canonicalizes a JSON array payload (such as <c>LayoutCatalogJson</c>) whose
    /// entries may be objects or primitives, enforcing depth, entry count, prohibited keys, CSS/XSS
    /// checks, and post-serialization character bounds.
    /// </summary>
    public static SanitizationResult ValidateAndSanitizeArrayJson(
        string? json,
        string fieldName,
        int maxLength = 20000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SanitizationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new SanitizationResult(
                false,
                null,
                $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 16,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );

            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return new SanitizationResult(false, null, $"{fieldName} must be a JSON array.");
            }

            if (!ValidateElement(doc.RootElement, fieldName, null, depth: 1, out var error))
            {
                return new SanitizationResult(false, null, error);
            }

            var serialized = JsonSerializer.Serialize(doc.RootElement);
            if (serialized.Length > maxLength)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} exceeds maximum allowed length of {maxLength} characters."
                );
            }

            return new SanitizationResult(true, serialized, null);
        }
        catch (JsonException)
        {
            return new SanitizationResult(false, null, $"{fieldName} is not valid JSON.");
        }
    }
}
