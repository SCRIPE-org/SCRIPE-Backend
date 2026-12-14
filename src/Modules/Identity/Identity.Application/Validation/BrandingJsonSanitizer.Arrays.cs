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
            if (items.Count > MaxContainerEntries)
            {
                return new SanitizationResult(
                    false,
                    null,
                    $"{fieldName} exceeds the maximum of {MaxContainerEntries} entries."
                );
            }

            foreach (var item in items)
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    return new SanitizationResult(
                        false,
                        null,
                        $"{fieldName} entries must be non-empty identifier strings."
                    );
                }

                var token = item.GetString();
                if (
                    string.IsNullOrWhiteSpace(token)
                    || ProhibitedKeys.Contains(token)
                    || !SafeIdentifierRegex.IsMatch(token)
                )
                {
                    return new SanitizationResult(
                        false,
                        null,
                        $"{fieldName} contains an invalid identifier '{token}'."
                    );
                }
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
