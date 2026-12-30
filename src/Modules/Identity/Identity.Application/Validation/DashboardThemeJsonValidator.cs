using System.Text.Json;
using System.Text.RegularExpressions;

namespace Identity.Application.Validation;

/// <summary>
/// Server-side validation for DashboardThemeJson blobs.
/// Validates key whitelist, hex color format, and JSON structure.
/// </summary>
public static partial class DashboardThemeJsonValidator
{
    /// <summary>
    /// Maximum allowed length for string values (prevents payload bombs in text fields like logoText).
    /// </summary>
    private const int MaxStringValueLength = 200;
    private const int MaxNestingDepth = 6;
    private const int MaxNestedEntries = 200;

    /// <summary>
    /// Strict validation outcome returned by <see cref="TryValidateStrict"/>.
    /// </summary>
    public readonly record struct StrictValidationResult(
        bool IsValid,
        string? SanitizedJson,
        string? ErrorMessage
    );

    /// <summary>
    /// Validates and sanitizes a dashboard theme JSON string in fail-closed mode.
    /// Rejects malformed JSON, CSS/script injection vectors, CSS escape sequences,
    /// non-string hex color overrides, invalid <c>toastDuration</c>, or excessive nesting depth.
    /// </summary>
    public static StrictValidationResult TryValidateStrict(
        string? json,
        string fieldName = "DashboardThemeJson",
        int maxLength = 20000
    )
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new StrictValidationResult(true, null, null);
        }

        if (json.Length > maxLength)
        {
            return new StrictValidationResult(
                false,
                null,
                $"{fieldName}: Exceeds maximum allowed length of {maxLength} characters."
            );
        }

        var sanitized = ValidateAndSanitize(
            json,
            out var errors,
            rejectUnsafeErrors: out var blockingError
        );
        if (blockingError != null)
        {
            return new StrictValidationResult(false, null, $"{fieldName}: {blockingError}");
        }

        if (sanitized == null && errors.Count > 0)
        {
            return new StrictValidationResult(false, null, $"{fieldName}: {errors[0]}");
        }

        if (sanitized != null && sanitized.Length > maxLength)
        {
            return new StrictValidationResult(
                false,
                null,
                $"{fieldName}: Exceeds maximum allowed length of {maxLength} characters."
            );
        }

        return new StrictValidationResult(true, sanitized, null);
    }

    /// <summary>
    /// Validates and sanitizes a DashboardThemeJson string.
    /// Returns a sanitized version with only known keys and validated values.
    /// Returns null if the input is null/empty (allowed — means "no dashboard settings").
    /// </summary>
    /// <param name="json">The raw JSON string to validate.</param>
    /// <param name="errors">List of validation errors found.</param>
    /// <returns>Sanitized JSON string, or null if input is null/empty.</returns>
    public static string? ValidateAndSanitize(string? json, out List<string> errors) =>
        ValidateAndSanitize(json, out errors, out _);

    private static string? ValidateAndSanitize(
        string? json,
        out List<string> errors,
        out string? rejectUnsafeErrors
    )
    {
        errors = [];
        rejectUnsafeErrors = null;

        if (string.IsNullOrWhiteSpace(json))
            return null;

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    MaxDepth = 16,
                    AllowTrailingCommas = false,
                    CommentHandling = JsonCommentHandling.Disallow,
                }
            );
        }
        catch (JsonException ex)
        {
            var msg = $"Invalid JSON: {ex.Message}";
            errors.Add(msg);
            rejectUnsafeErrors = msg;
            return null;
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                const string msg = "DashboardThemeJson must be a JSON object";
                errors.Add(msg);
                rejectUnsafeErrors = msg;
                return null;
            }

            var sanitized = new Dictionary<string, JsonElement>();

            var explicitTopLevelKeys = new HashSet<string>(StringComparer.Ordinal);

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (
                    prop.Name.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                    || prop.Name.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                    || prop.Name.Equals("__proto__", StringComparison.OrdinalIgnoreCase)
                    || prop.Name.Equals("constructor", StringComparison.OrdinalIgnoreCase)
                    || prop.Name.Equals("prototype", StringComparison.OrdinalIgnoreCase)
                )
                {
                    var msg = $"Prohibited key rejected: \"{prop.Name}\"";
                    errors.Add(msg);
                    rejectUnsafeErrors ??= msg;
                    continue;
                }

                // Normalize logical preference container objects (appearance/layout/accessibility)
                // into flat KnownSettingsKeys so allowlisted nested paths are never silently dropped.
                if (
                    prop.Value.ValueKind == JsonValueKind.Object
                    && PreferencePathCanonicalizer.IsLogicalContainerRoot(prop.Name)
                )
                {
                    PreferencePathCanonicalizer.NormalizeLogicalContainer(
                        prop.Name,
                        prop.Value,
                        sanitized,
                        explicitTopLevelKeys,
                        MaxStringValueLength,
                        errors,
                        ref rejectUnsafeErrors
                    );
                    continue;
                }

                // Strip unknown keys
                if (!KnownSettingsKeys.Contains(prop.Name))
                {
                    if (
                        BrandingJsonSanitizer.ContainsDangerousCssOrScript(
                            prop.Name,
                            out var keyReason
                        )
                    )
                    {
                        var keyMsg = $"Unsafe key \"{prop.Name}\": {keyReason}";
                        errors.Add(keyMsg);
                        rejectUnsafeErrors ??= keyMsg;
                    }
                    else
                    {
                        errors.Add($"Unknown key stripped: \"{prop.Name}\"");
                    }
                    continue;
                }

                // Validate hex color values (must be JSON string when present)
                if (HexColorKeys.Contains(prop.Name))
                {
                    if (prop.Value.ValueKind != JsonValueKind.String)
                    {
                        var msg = $"Hex color property \"{prop.Name}\" must be a string.";
                        errors.Add(msg);
                        rejectUnsafeErrors ??= msg;
                        continue;
                    }

                    var colorValue = prop.Value.GetString() ?? "";
                    if (colorValue.Length > 0 && !HexColorRegex().IsMatch(colorValue))
                    {
                        var msg =
                            $"Invalid hex color for \"{prop.Name}\": \"{colorValue}\" (expected #RRGGBB)";
                        errors.Add(msg);
                        rejectUnsafeErrors ??= msg;
                        continue;
                    }
                }

                // Validate top-level string length and dangerous CSS/script payloads
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var strValue = prop.Value.GetString();
                    if (strValue != null && strValue.Length > MaxStringValueLength)
                    {
                        var lenMsg =
                            $"Value too long for \"{prop.Name}\": {strValue.Length} chars (max {MaxStringValueLength})";
                        errors.Add(lenMsg);
                        rejectUnsafeErrors ??= lenMsg;
                        continue;
                    }

                    if (
                        BrandingJsonSanitizer.ContainsDangerousCssOrScript(
                            strValue,
                            out var dangerReason
                        )
                    )
                    {
                        var msg = $"Unsafe value for \"{prop.Name}\": {dangerReason}";
                        errors.Add(msg);
                        rejectUnsafeErrors ??= msg;
                        continue;
                    }
                }

                // Validate toastDuration range safely (TryGetInt32 avoids FormatException)
                if (prop.Name == "toastDuration")
                {
                    if (
                        prop.Value.ValueKind != JsonValueKind.Number
                        || !prop.Value.TryGetInt32(out var duration)
                        || duration < 500
                        || duration > 30000
                    )
                    {
                        var msg = "toastDuration must be an integer between 500 and 30000.";
                        errors.Add(msg);
                        rejectUnsafeErrors ??= msg;
                        continue;
                    }
                }

                // Recursively inspect nested containers (greeting, kpiCards, charts, layout, etc.)
                if (
                    prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                    && !ValidateNestedElement(
                        prop.Value,
                        prop.Name,
                        depth: 2,
                        errors,
                        out var nestedDanger
                    )
                )
                {
                    rejectUnsafeErrors ??= nestedDanger;
                    continue;
                }

                explicitTopLevelKeys.Add(prop.Name);
                sanitized[prop.Name] = prop.Value.Clone();
            }

            return JsonSerializer.Serialize(sanitized);
        }
    }
}
