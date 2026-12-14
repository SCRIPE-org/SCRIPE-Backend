using System.Text.Json;
using System.Text.Json.Nodes;

namespace Identity.Application.Validation;

/// <summary>
/// Legacy built-in theme and stored draft normalization helpers for <see cref="BrandingJsonSanitizer"/>.
/// </summary>
public static partial class BrandingJsonSanitizer
{
    /// <summary>
    /// Strips empty/whitespace legacy <c>customCss</c>/<c>custom_css</c> keys emitted by older
    /// built-in theme builders (e.g. <c>scripe-default</c>) while preserving any non-empty values
    /// so unsafe CSS injection continues to fail fail-closed validation.
    /// </summary>
    internal static string? StripEmptyLegacyCustomCss(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return json;
        }

        try
        {
            var node = JsonNode.Parse(json);
            if (node is null || !StripEmptyCustomCssKeys(node))
            {
                return json;
            }

            return node.ToJsonString();
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static bool StripEmptyCustomCssKeys(JsonNode node)
    {
        var modified = false;
        switch (node)
        {
            case JsonObject obj:
            {
                List<string>? toRemove = null;
                foreach (var kvp in obj)
                {
                    if (
                        (
                            kvp.Key.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                            || kvp.Key.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                        )
                        && kvp.Value is JsonValue val
                        && val.TryGetValue<string>(out var str)
                        && string.IsNullOrWhiteSpace(str)
                    )
                    {
                        toRemove ??= [];
                        toRemove.Add(kvp.Key);
                    }
                    else if (kvp.Value is not null && StripEmptyCustomCssKeys(kvp.Value))
                    {
                        modified = true;
                    }
                }

                if (toRemove is not null)
                {
                    foreach (var key in toRemove)
                    {
                        obj.Remove(key);
                    }

                    modified = true;
                }

                break;
            }

            case JsonArray arr:
            {
                foreach (var item in arr)
                {
                    if (item is not null && StripEmptyCustomCssKeys(item))
                    {
                        modified = true;
                    }
                }

                break;
            }
        }

        return modified;
    }
}
