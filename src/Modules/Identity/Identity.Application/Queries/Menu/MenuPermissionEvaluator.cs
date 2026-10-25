namespace Identity.Application.Queries.Menu;

/// <summary>
/// Evaluates view permissions for menu items and navigation routes,
/// supporting both coarse ({resource}.view) and granular ({resource}.view_self, {resource}.view_details) permissions.
/// </summary>
public static class MenuPermissionEvaluator
{
    public static bool HasResourceViewPermission(string? resource, ISet<string> permissions)
    {
        if (string.IsNullOrWhiteSpace(resource))
            return true;

        if (permissions == null || permissions.Count == 0)
            return false;

        // Split alternatives separated by '|' (OR logic)
        var alternatives = resource.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (alternatives.Length == 0)
            return true;

        foreach (var alternative in alternatives)
        {
            if (EvaluateAlternative(alternative, permissions))
                return true;
        }

        return false;
    }

    private static bool EvaluateAlternative(string alternative, ISet<string> permissions)
    {
        // Split conjunctions separated by '&' or '+' (AND logic)
        var tokens = alternative.Split(['&', '+'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
            return true;

        foreach (var token in tokens)
        {
            // If the token contains a dot, it represents an explicit permission code (e.g. "tenants.view_self")
            // Otherwise, it represents a resource name defaulting to "{resource}.view"
            var requiredPerm = token.Contains('.') ? token : $"{token}.view";

            if (!permissions.Contains(requiredPerm))
                return false;
        }

        return true;
    }
}
