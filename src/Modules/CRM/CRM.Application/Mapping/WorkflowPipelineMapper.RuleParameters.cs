using System.Text.Json;

namespace CRM.Application.Mapping;

/// <summary>
/// Rule parameter parsing helpers for <see cref="WorkflowPipelineMapper"/>.
/// </summary>
public static partial class WorkflowPipelineMapper
{
    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return new List<string>();
        }
    }

    private static Dictionary<string, string>? ParseRuleParams(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                dict[prop.Name] = ExtractJsonPropertyValue(prop.Name, prop.Value);
            }
            NormalizeRuleParamAliases(dict);
            return dict;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ExtractJsonPropertyValue(string propName, JsonElement val)
    {
        if (val.ValueKind == JsonValueKind.String)
        {
            return val.GetString() ?? string.Empty;
        }

        if (
            val.ValueKind == JsonValueKind.Array
            && !string.Equals(propName, "conditionsJson", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(propName, "playbookTasks", StringComparison.OrdinalIgnoreCase)
        )
        {
            var items = new List<string>();
            var allStrings = true;
            foreach (var el in val.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String)
                {
                    var s = el.GetString();
                    if (!string.IsNullOrWhiteSpace(s))
                    {
                        items.Add(s.Trim());
                    }
                }
                else
                {
                    allStrings = false;
                    break;
                }
            }

            if (allStrings)
            {
                return string.Join(",", items);
            }
        }

        return val.GetRawText();
    }

    private static void NormalizeRuleParamAliases(Dictionary<string, string>? dict)
    {
        if (dict is null)
        {
            return;
        }

        if (!dict.ContainsKey("principals"))
        {
            if (dict.TryGetValue("approverRoles", out var ar) && !string.IsNullOrWhiteSpace(ar))
            {
                dict["principals"] = ar;
            }
            else if (
                dict.TryGetValue("allowedPrincipals", out var ap) && !string.IsNullOrWhiteSpace(ap)
            )
            {
                dict["principals"] = ap;
            }
        }
    }
}
