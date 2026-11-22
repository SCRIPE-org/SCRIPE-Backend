using System.Text.Json;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="MenuAccessEvaluator"/> evaluating PBAC permission chains and workspace inheritance.
/// </summary>
public sealed partial class MenuAccessEvaluator
{
    private static bool EvaluateChainPbac(
        MenuAccessEvaluationContext context,
        WorkspaceEntity? owningWorkspace,
        IReadOnlyList<MenuItem> chain,
        HashSet<string> effectivePermissions,
        ref bool requiresPlatformViaPermission
    )
    {
        var isTenantBound = context.ClaimTenantId.HasValue && !context.IsSystemProtectedAdmin;
        var bypassesPbac = context.IsSuperAdmin || context.IsSystemProtectedAdmin;

        if (!string.IsNullOrWhiteSpace(owningWorkspace?.RequiredPermission))
        {
            var isPlatformPerm = RequiresPlatformOnlyPermission(
                owningWorkspace.RequiredPermission,
                context.AdminPermissions,
                effectivePermissions,
                context.PlatformOnlyPermissions
            );
            if (isPlatformPerm)
            {
                if (isTenantBound)
                {
                    return false;
                }

                requiresPlatformViaPermission = true;
            }

            if (
                !bypassesPbac
                && !MenuPermissionEvaluator.HasResourceViewPermission(
                    owningWorkspace.RequiredPermission,
                    effectivePermissions
                )
            )
            {
                return false;
            }
        }

        foreach (var node in chain)
        {
            if (string.IsNullOrWhiteSpace(node.Resource))
            {
                continue;
            }

            var isPlatformPerm = RequiresPlatformOnlyPermission(
                node.Resource,
                context.AdminPermissions,
                effectivePermissions,
                context.PlatformOnlyPermissions
            );
            if (isPlatformPerm)
            {
                if (isTenantBound)
                {
                    return false;
                }

                requiresPlatformViaPermission = true;
            }

            if (
                !bypassesPbac
                && !MenuPermissionEvaluator.HasResourceViewPermission(
                    node.Resource,
                    effectivePermissions
                )
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool EvaluateChainTenantScope(
        IReadOnlyList<MenuItem> chain,
        Guid? effectiveTenantId
    )
    {
        foreach (var node in chain)
        {
            if (string.IsNullOrWhiteSpace(node.TenantScopeJson))
            {
                continue;
            }

            try
            {
                var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(node.TenantScopeJson);
                if (scopedTenants is { Count: > 0 })
                {
                    if (
                        !effectiveTenantId.HasValue
                        || !scopedTenants.Contains(effectiveTenantId.Value)
                    )
                    {
                        return false;
                    }
                }
            }
            catch (JsonException)
            {
                return false;
            }
        }

        return true;
    }

    private static string? FindFirstDisabledFeature(
        WorkspaceEntity? owningWorkspace,
        IReadOnlyList<MenuItem> chain,
        IReadOnlySet<string> unlockedFlags
    )
    {
        if (
            !string.IsNullOrWhiteSpace(owningWorkspace?.FeatureFlag)
            && !unlockedFlags.Contains(owningWorkspace.FeatureFlag.Trim())
        )
        {
            return owningWorkspace.FeatureFlag.Trim();
        }

        foreach (var node in chain)
        {
            if (
                !string.IsNullOrWhiteSpace(node.FeatureFlag)
                && !unlockedFlags.Contains(node.FeatureFlag.Trim())
            )
            {
                return node.FeatureFlag.Trim();
            }
        }

        return null;
    }

    private static bool IsHiddenByMenuOverride(
        IReadOnlyList<MenuItem> chain,
        MenuAccessEvaluationContext context
    )
    {
        foreach (var node in chain)
        {
            if (context.OverridesByMenuItemId.TryGetValue(node.Id, out var ov) && ov.IsHidden)
            {
                return true;
            }
        }

        var leaf = chain[^1];
        if (
            context.OverridesByMenuItemId.TryGetValue(leaf.Id, out var leafOv)
            && leafOv.ParentMenuItemIdOverride.HasValue
            && leafOv.ParentMenuItemIdOverride.Value != Guid.Empty
            && context.OverridesByMenuItemId.TryGetValue(
                leafOv.ParentMenuItemIdOverride.Value,
                out var targetParentOv
            )
            && targetParentOv.IsHidden
        )
        {
            return true;
        }

        return false;
    }

    private static bool RequiresPlatformOnlyPermission(
        string? resource,
        IReadOnlySet<string> heldPermissions,
        HashSet<string> effectivePermissions,
        IReadOnlySet<string> platformOnlyPermissions
    )
    {
        if (string.IsNullOrWhiteSpace(resource) || platformOnlyPermissions.Count == 0)
        {
            return false;
        }

        var alternatives = resource.Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (alternatives.Length == 0)
        {
            return false;
        }

        // An OR expression requires platform context only if no non-platform alternative applies.
        var anyNonPlatformAlternativeSatisfied = false;
        var anyPlatformAlternative = false;

        foreach (var alt in alternatives)
        {
            var tokens = alt.Split('&', StringSplitOptions.RemoveEmptyEntries);
            var altRequiresPlatform = false;

            foreach (var rawToken in tokens)
            {
                var token = rawToken.Trim();
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }

                if (token.Contains('.', StringComparison.Ordinal))
                {
                    if (platformOnlyPermissions.Contains(token))
                    {
                        altRequiresPlatform = true;
                        break;
                    }
                }
                else
                {
                    var prefix = token + ".";
                    var matchingHeld = heldPermissions
                        .Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (
                        matchingHeld.Count > 0
                        && matchingHeld.All(p => platformOnlyPermissions.Contains(p))
                    )
                    {
                        altRequiresPlatform = true;
                        break;
                    }
                }
            }

            if (altRequiresPlatform)
            {
                anyPlatformAlternative = true;
            }
            else if (MenuPermissionEvaluator.HasResourceViewPermission(alt, effectivePermissions))
            {
                anyNonPlatformAlternativeSatisfied = true;
            }
        }

        return anyPlatformAlternative && !anyNonPlatformAlternativeSatisfied;
    }
}
