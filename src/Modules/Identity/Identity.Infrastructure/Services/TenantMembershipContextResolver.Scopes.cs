using Core.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Permission-scope widening and intersection helpers for
/// <see cref="TenantMembershipContextResolver"/>.
/// </summary>
public sealed partial class TenantMembershipContextResolver
{
    private static TenantMembershipSecurityContext EmptyContext() =>
        new(
            Array.Empty<string>(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );

    private static (
        HashSet<string> Permissions,
        Dictionary<string, string> PermissionScopes
    ) BuildAllowedPermissionsAndScopes(
        IEnumerable<RolePermissionGrant> grants,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId
    )
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var winningScopes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var grant in grants)
        {
            if (!allowedByPermissionId.TryGetValue(grant.PermissionId, out var code))
            {
                continue;
            }

            permissions.Add(code);
            var candidate = string.IsNullOrWhiteSpace(grant.ScopeOverride)
                ? null
                : grant.ScopeOverride.Trim();

            if (!winningScopes.TryGetValue(code, out var existing))
            {
                winningScopes[code] = candidate;
                continue;
            }

            var candidateRank = ScopeRank(candidate);
            var existingRank = ScopeRank(existing);
            if (
                candidateRank > existingRank
                || (candidateRank == existingRank && candidate is null && existing is not null)
            )
            {
                winningScopes[code] = candidate;
            }
        }

        var permissionScopes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, scope) in winningScopes)
        {
            if (!string.IsNullOrWhiteSpace(scope))
            {
                permissionScopes[code] = scope;
            }
        }

        return (permissions, permissionScopes);
    }

    private static int ScopeRank(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            // An active role without ScopeOverride grants unrestricted access within target tenant.
            return 2;
        }

        return scope.Trim().ToLowerInvariant() switch
        {
            "own" => 1,
            "own_tenant" => 2,
            "hierarchy" or "context_tenant" => 3,
            "all" or "all_tenants" or "global" => 4,
            _ => 2,
        };
    }

    private sealed record RolePermissionGrant(Guid PermissionId, string? ScopeOverride);
}
