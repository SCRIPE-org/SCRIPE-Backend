using System.Text.Json;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Custom exit-field checklist evaluation helper for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    internal static bool IsCustomExitFieldPopulated(
        string? checklistOrCustomJson,
        string customFieldKey
    )
    {
        if (string.IsNullOrWhiteSpace(checklistOrCustomJson))
        {
            return false;
        }

        var bareKey = customFieldKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
            ? customFieldKey.Substring("custom:".Length)
            : customFieldKey;

        try
        {
            using var doc = JsonDocument.Parse(checklistOrCustomJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            static bool HasPopulatedProperty(JsonElement obj, string fullKey, string shortKey)
            {
                foreach (var prop in obj.EnumerateObject())
                {
                    if (
                        string.Equals(prop.Name, fullKey, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(prop.Name, shortKey, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return prop.Value.ValueKind switch
                        {
                            JsonValueKind.String => !string.IsNullOrWhiteSpace(
                                prop.Value.GetString()
                            ),
                            JsonValueKind.True => true,
                            JsonValueKind.Number => true,
                            _ => false,
                        };
                    }
                }
                return false;
            }

            if (HasPopulatedProperty(doc.RootElement, customFieldKey, bareKey))
            {
                return true;
            }

            if (
                doc.RootElement.TryGetProperty("customFields", out var cfEl)
                && cfEl.ValueKind == JsonValueKind.Object
            )
            {
                return HasPopulatedProperty(cfEl, customFieldKey, bareKey);
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }
}
