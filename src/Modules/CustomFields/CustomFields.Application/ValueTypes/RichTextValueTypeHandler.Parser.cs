using System.Text.Json;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the RichTextValueTypeHandler type.
/// </summary>
public sealed partial class RichTextValueTypeHandler
{
    /// <summary>
    /// Extracts and parses the incoming rich-text value from wire JSON.
    /// Wire shape expects a single-key JSON object: { "html": "<p>content</p>" }.
    ///
    /// Bare strings and primitive scalar formats are rejected because raw string payloads
    /// are stripped of HTML tags by the input sanitization middleware before reaching handlers.
    /// Direct in-process construction via <see cref="RichTextInput"/> is supported.
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is RichTextInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, false);
        }

        if (!TryReadStringProperty(element, "html", out var html))
        {
            return (null, false);
        }

        return (new RichTextInput(html), true);
    }

    /// <summary>
    /// Safely attempts to read an optional string property from a JSON element.
    /// Returns true if absent or null, and false if a non-string token is encountered.
    /// </summary>
    private static bool TryReadStringProperty(JsonElement element, string name, out string? value)
    {
        value = null;

        if (
            !element.TryGetProperty(name, out var property)
            || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        )
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString();
        return true;
    }

    /// <summary>
    /// Checks whether the rich-text input contains actual content.
    /// Whitespace-only content is treated as empty.
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not RichTextInput input)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(input.Html);
    }
}

/// <summary>
/// Parsed rich-text payload representing raw HTML input awaiting sanitization and length validation.
/// </summary>
/// <param name="Html">The submitted HTML markup before allowlist sanitization.</param>
/// <summary>
/// Represents the RichTextInput type.
/// </summary>
public sealed record RichTextInput(string? Html);

/// <summary>
/// Projected rich-text payload representing sanitized HTML markup ready for client consumption.
/// </summary>
/// <param name="Html">The stored, sanitized HTML markup.</param>
/// <summary>
/// Represents the RichTextProjection type.
/// </summary>
public sealed record RichTextProjection(string Html);
