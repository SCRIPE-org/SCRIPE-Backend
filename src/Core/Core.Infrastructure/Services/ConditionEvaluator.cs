using System.Text.Json;
using System.Text.Json.Nodes;

namespace Core.Infrastructure.Services;

/// <summary>
/// Evaluates JSON conditions against context data for workflow branching.
/// 
/// Condition format:
/// { "property": "amount", "operator": "gte", "value": 1000 }
/// { "logic": "and", "conditions": [ ... ] }
/// 
/// Operators: eq, neq, gt, gte, lt, lte, contains, startsWith, endsWith, isNull, isNotNull
/// Logic: and, or
/// </summary>
public class ConditionEvaluator : Application.Abstractions.Workflows.IConditionEvaluator
{
    public bool Evaluate(string conditionJson, string contextJson)
    {
        if (string.IsNullOrWhiteSpace(conditionJson) || conditionJson == "{}")
            return true; // No condition = always true

        var condition = JsonNode.Parse(conditionJson);
        var context = JsonNode.Parse(contextJson);
        if (condition == null || context == null) return false;

        return EvaluateNode(condition, context);
    }

    public Application.Abstractions.Workflows.ConditionValidationResult Validate(string conditionJson)
    {
        var errors = new List<string>();
        try
        {
            var node = JsonNode.Parse(conditionJson);
            if (node == null)
            {
                errors.Add("Condition JSON is null.");
                return new(false, errors);
            }

            ValidateNode(node, errors, "root");
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON: {ex.Message}");
        }
        return new(errors.Count == 0, errors);
    }

    private static bool EvaluateNode(JsonNode condition, JsonNode context)
    {
        // Compound condition (and/or)
        var logic = condition["logic"]?.GetValue<string>();
        if (logic != null)
        {
            var conditions = condition["conditions"]?.AsArray();
            if (conditions == null) return false;

            return logic.ToLowerInvariant() switch
            {
                "and" => conditions.All(c => c != null && EvaluateNode(c, context)),
                "or" => conditions.Any(c => c != null && EvaluateNode(c, context)),
                _ => false
            };
        }

        // Simple condition
        var property = condition["property"]?.GetValue<string>();
        var op = condition["operator"]?.GetValue<string>();
        if (property == null || op == null) return false;

        var contextValue = context[property];
        var compareValue = condition["value"];

        return op.ToLowerInvariant() switch
        {
            "eq" => JsonValuesEqual(contextValue, compareValue),
            "neq" => !JsonValuesEqual(contextValue, compareValue),
            "gt" => CompareNumeric(contextValue, compareValue) > 0,
            "gte" => CompareNumeric(contextValue, compareValue) >= 0,
            "lt" => CompareNumeric(contextValue, compareValue) < 0,
            "lte" => CompareNumeric(contextValue, compareValue) <= 0,
            "contains" => GetString(contextValue)?.Contains(GetString(compareValue) ?? "", StringComparison.OrdinalIgnoreCase) == true,
            "startswith" => GetString(contextValue)?.StartsWith(GetString(compareValue) ?? "", StringComparison.OrdinalIgnoreCase) == true,
            "endswith" => GetString(contextValue)?.EndsWith(GetString(compareValue) ?? "", StringComparison.OrdinalIgnoreCase) == true,
            "isnull" => contextValue == null,
            "isnotnull" => contextValue != null,
            _ => false
        };
    }

    private static bool JsonValuesEqual(JsonNode? a, JsonNode? b)
    {
        if (a == null && b == null) return true;
        if (a == null || b == null) return false;
        return a.ToJsonString() == b.ToJsonString();
    }

    private static int CompareNumeric(JsonNode? a, JsonNode? b)
    {
        var va = a?.GetValue<decimal>() ?? 0m;
        var vb = b?.GetValue<decimal>() ?? 0m;
        return va.CompareTo(vb);
    }

    private static string? GetString(JsonNode? node) => node?.GetValue<string>();

    private static void ValidateNode(JsonNode node, List<string> errors, string path)
    {
        if (node["logic"] != null)
        {
            var conditions = node["conditions"]?.AsArray();
            if (conditions == null)
                errors.Add($"{path}: compound condition requires 'conditions' array.");
            else
            {
                for (int i = 0; i < conditions.Count; i++)
                {
                    if (conditions[i] != null)
                        ValidateNode(conditions[i]!, errors, $"{path}.conditions[{i}]");
                }
            }
        }
        else
        {
            if (node["property"] == null) errors.Add($"{path}: 'property' is required.");
            if (node["operator"] == null) errors.Add($"{path}: 'operator' is required.");
        }
    }
}
