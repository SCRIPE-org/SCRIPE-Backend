using System.Text.Json;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Services;

/// <summary>
/// Evaluates a recommendation rule's ConditionJson against a user's onboarding answers.
/// Pure application service — no database or infrastructure dependencies.
/// Thread-safe: stateless with a static JsonSerializerOptions instance.
/// </summary>
public sealed class ConditionMatcherService : IConditionMatcher
{
    private static readonly JsonSerializerOptions _opts = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <inheritdoc />
    public bool Matches(
        string conditionJson,
        IReadOnlyDictionary<string, IReadOnlyList<string>> answers
    )
    {
        if (string.IsNullOrWhiteSpace(conditionJson))
            return true;

        Dictionary<string, JsonElement>? conditions;
        try
        {
            conditions = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                conditionJson,
                _opts
            );
        }
        catch
        {
            return false;
        }

        if (conditions is null || conditions.Count == 0)
            return true;

        foreach (var (key, expected) in conditions)
        {
            if (!answers.TryGetValue(key, out var actual) || actual.Count == 0)
                return false;

            if (expected.ValueKind == JsonValueKind.String)
            {
                // Equality: user must have selected this exact value
                var expectedStr = expected.GetString()!;
                if (!actual.Contains(expectedStr, StringComparer.OrdinalIgnoreCase))
                    return false;
            }
            else if (expected.ValueKind == JsonValueKind.Array)
            {
                // Membership: at least one expected value must appear in actual answers
                var expectedValues = expected
                    .EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString()!)
                    .ToList();

                var hasMatch = expectedValues.Any(ev =>
                    actual.Contains(ev, StringComparer.OrdinalIgnoreCase)
                );

                if (!hasMatch)
                    return false;
            }
            else
            {
                // Unknown value kind — fail safe
                return false;
            }
        }

        return true;
    }
}
