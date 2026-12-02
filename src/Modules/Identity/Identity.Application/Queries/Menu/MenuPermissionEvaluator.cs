namespace Identity.Application.Queries.Menu;

/// <summary>
/// Evaluates view permissions for menu items and navigation routes,
/// supporting both coarse ({resource}.view) and granular ({resource}.view_self, {resource}.view_details) permissions.
/// </summary>
public static class MenuPermissionEvaluator
{
    /// <summary>
    /// Determines whether the provided permission set grants view access for the specified resource expression.
    /// </summary>
    /// <param name="resource">The resource identifier or pipe-delimited list of alternative resource expressions.</param>
    /// <param name="permissions">The set of granted permission keys for the current principal.</param>
    /// <returns><see langword="true"/> if access is permitted; otherwise, <see langword="false"/>.</returns>
    public static bool HasResourceViewPermission(string? resource, ISet<string> permissions)
    {
        if (string.IsNullOrWhiteSpace(resource))
            return true;

        if (permissions == null || permissions.Count == 0)
            return false;

        // Split alternatives separated by '|' (OR logic)
        var alternatives = resource.Split(
            '|',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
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
        var tokens = alternative.Split(
            ['&', '+'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        if (tokens.Length == 0)
            return true;

        foreach (var token in tokens)
        {
            // 1. Direct match (e.g. explicit "crm.leads.read" or "tenants.view_self")
            if (permissions.Contains(token))
                continue;

            // 2. Resource name defaulting to "{resource}.view" (e.g. "tenants" -> "tenants.view", "crm.leads" -> "crm.leads.view")
            if (permissions.Contains($"{token}.view"))
                continue;

            // 3. Fallback to "{resource}.read" for modules whose read permission is .read (e.g. "crm.activities" -> "crm.activities.read")
            if (permissions.Contains($"{token}.read"))
                continue;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Extracts the base resource name from a resource permission string by stripping
    /// only trailing action suffixes (.view, .read, .view_self, .view_details, .manage, .create, .update, .delete).
    /// For composite or chained resources (e.g. "crm.leads.read|crm.opportunities.read"), the first token is evaluated.
    /// Preserves dotted module prefixes (e.g. "crm.leads.read" -> "crm.leads").
    /// </summary>
    public static string? GetBaseResource(string? resource)
    {
        if (string.IsNullOrWhiteSpace(resource))
            return null;

        var firstToken = resource
            .Split(
                ['|', '&', '+'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstToken))
            return null;

        var lastDotIndex = firstToken.LastIndexOf('.');
        if (lastDotIndex > 0)
        {
            var suffix = firstToken[(lastDotIndex + 1)..];
            if (
                suffix
                is "view"
                    or "read"
                    or "view_self"
                    or "view_details"
                    or "manage"
                    or "create"
                    or "update"
                    or "delete"
            )
                return firstToken[..lastDotIndex];
        }

        return firstToken;
    }
}
