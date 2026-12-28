using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Persistence.Seeding;

public static partial class PermissionSeeder
{
    // These historical actions now exist on both account families. Their code,
    // category and even feature can coincide across generations.
    private static readonly HashSet<string> ReusedAccountActions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "view",
        "create",
        "update",
        "delete",
        "import",
        "export",
        "reset_password",
        "impersonate",
    };

    private static void RequireAccountPermissionOwnership(
        List<(PermissionDefinition Def, int Order)> definitions,
        List<Permission> existingPermissions,
        bool requireCompleteCatalog
    )
    {
        const string UserMarker = "users.assign_roles";
        const string CustomerMarker = "customer-accounts.unlock";

        if (!requireCompleteCatalog && existingPermissions.Count == 0)
            return;

        var declared = new Dictionary<string, PermissionDefinition>(
            StringComparer.OrdinalIgnoreCase
        );
        var protectedAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (def, _) in definitions)
        {
            var account = IsAccountResource(def.Resource);
            if (requireCompleteCatalog && IsRetiredKey(def.Resource, def.Code))
                throw UnresolvedOwnership();

            // A partial provider must not manufacture the ownership markers that
            // would let a subsequent full sync adopt an ambiguous retained pair.
            if (
                account
                && (
                    requireCompleteCatalog
                    || ReusedAccountActions.Contains(def.Action)
                    || def.Code.Equals(UserMarker, StringComparison.OrdinalIgnoreCase)
                    || def.Code.Equals(CustomerMarker, StringComparison.OrdinalIgnoreCase)
                )
            )
                declared.TryAdd(def.Code, def);

            // A partial provider could otherwise move or copy grants through the
            // generic rename path without declaring the original account resource.
            if (def.RenamedFrom is not { Count: > 0 } aliases)
                continue;
            foreach (var alias in aliases)
            {
                if (
                    account
                    || alias.StartsWith("users.", StringComparison.OrdinalIgnoreCase)
                    || alias.StartsWith("customer-accounts.", StringComparison.OrdinalIgnoreCase)
                    || alias.StartsWith("admins.", StringComparison.OrdinalIgnoreCase)
                )
                    protectedAliases.Add(alias);
            }
        }
        // Reject an incomplete first install before persisting a catalog that
        // the next startup would be unable to distinguish from a legacy one.
        if (requireCompleteCatalog)
            RequireDistinctFamilies(declared.ContainsKey);
        else if (declared.Count == 0 && protectedAliases.Count == 0)
            return;

        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var permission in existingPermissions)
        {
            // Include retired database keys even if soft-deleted. Never prune the
            // evidence or adopt a destination before the IDs have been reconciled.
            var code = $"{permission.Resource}.{permission.Action}";
            if (protectedAliases.Contains(code) || IsRetiredKey(permission.Resource, code))
                throw UnresolvedOwnership();

            if (!IsAccountResource(permission.Resource))
                continue;

            if (requireCompleteCatalog && !declared.ContainsKey(code))
                throw UnresolvedOwnership();

            if (!ReusedAccountActions.Contains(permission.Action))
            {
                // These distinct actions identify separate catalog families. Their
                // descriptions and feature metadata can still be refreshed normally.
                if (permission.IsSystem && permission.IsActive && !permission.IsDeleted)
                    present.Add(code);
                continue;
            }

            if (
                !present.Add(code)
                || !permission.IsSystem
                || permission.IsDeleted
                || !permission.IsActive
                || !declared.TryGetValue(code, out var definition)
                || permission.RequiredModule != definition.RequiredModule
                || permission.RequiredFeature != definition.RequiredFeature
            )
                throw UnresolvedOwnership();
        }

        RequireDistinctFamilies(present.Contains);

        static void RequireDistinctFamilies(Func<string, bool> contains)
        {
            foreach (var action in ReusedAccountActions)
            {
                if (!contains($"users.{action}"))
                    continue;

                // A pair alone is ambiguous. Require separate, system-owned actions
                // unique to each family. This cannot recover previously misassigned IDs.
                if (
                    !contains($"customer-accounts.{action}")
                    || !contains(UserMarker)
                    || !contains(CustomerMarker)
                )
                    throw UnresolvedOwnership();
            }
        }

        static bool IsRetiredKey(string resource, string code) =>
            resource.Equals("admins", StringComparison.OrdinalIgnoreCase)
            || code.Equals("users.unlock", StringComparison.OrdinalIgnoreCase)
            || code.Equals("users.assign_group", StringComparison.OrdinalIgnoreCase);

        static bool IsAccountResource(string resource) =>
            resource.Equals("users", StringComparison.OrdinalIgnoreCase)
            || resource.Equals("customer-accounts", StringComparison.OrdinalIgnoreCase);

        static InvalidOperationException UnresolvedOwnership() =>
            new(
                "Cannot verify retained account permission ownership. Reconcile customer account and operational user IDs and grants before retrying permission sync."
            );
    }
}
