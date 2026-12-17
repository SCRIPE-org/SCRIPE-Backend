using System.Buffers;
using System.Text;
using System.Text.Json;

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
    /// Tolerates duplicate object keys in pre-existing stored drafts without throwing.
    /// </summary>
    internal static string? StripEmptyLegacyCustomCss(string? json)
    {
        if (
            string.IsNullOrWhiteSpace(json)
            || (
                !json.Contains('\\')
                && !json.Contains("customCss", StringComparison.OrdinalIgnoreCase)
                && !json.Contains("custom_css", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return json;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var modified = false;
            var buffer = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(buffer))
            {
                WriteElementWithoutEmptyCustomCss(doc.RootElement, writer, ref modified);
            }

            return modified ? Encoding.UTF8.GetString(buffer.WrittenSpan) : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static void WriteElementWithoutEmptyCustomCss(
        JsonElement element,
        Utf8JsonWriter writer,
        ref bool modified
    )
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                writer.WriteStartObject();
                // Last-wins deduplication prevents JsonObject/writer duplicate-key errors on legacy drafts.
                var orderedProps = new List<(string Name, JsonElement Value)>();
                var indexByName = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var prop in element.EnumerateObject())
                {
                    if (indexByName.TryGetValue(prop.Name, out var existingIdx))
                    {
                        orderedProps[existingIdx] = (prop.Name, prop.Value);
                        modified = true;
                    }
                    else
                    {
                        indexByName[prop.Name] = orderedProps.Count;
                        orderedProps.Add((prop.Name, prop.Value));
                    }
                }

                foreach (var (name, val) in orderedProps)
                {
                    if (
                        (
                            name.Equals("customCss", StringComparison.OrdinalIgnoreCase)
                            || name.Equals("custom_css", StringComparison.OrdinalIgnoreCase)
                        )
                        && val.ValueKind == JsonValueKind.String
                        && string.IsNullOrWhiteSpace(val.GetString())
                    )
                    {
                        modified = true;
                        continue;
                    }

                    writer.WritePropertyName(name);
                    WriteElementWithoutEmptyCustomCss(val, writer, ref modified);
                }

                writer.WriteEndObject();
                break;
            }

            case JsonValueKind.Array:
            {
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteElementWithoutEmptyCustomCss(item, writer, ref modified);
                }

                writer.WriteEndArray();
                break;
            }

            default:
                element.WriteTo(writer);
                break;
        }
    }
}
