using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Service for extracting security-related data from admin roles for token generation.
/// Centralizes logic that was previously duplicated across auth handlers.
/// </summary>
public sealed class AdminSecurityService : IAdminSecurityService
{
    /// <inheritdoc />
    public TokenGenerationModel ExtractTokenData(Admin admin)
    {
        // GetWithRolesAsync projection already filters:
        //   - !IsDeleted (at SQL level)
        //   - IsActive   (at SQL level)
        //   - ExpiresAt   (at SQL level)
        // So admin.AdminRoles contains ONLY active, non-deleted, non-expired roles.
        // This now includes both direct roles AND group-inherited roles (merged as synthetic AdminRole entries).
        var activeRoles = admin.AdminRoles.ToList();

        // Extract role codes
        var roles = activeRoles.Select(ar => ar.Role.Code).Distinct().ToList();

        // Extract permissions (RolePermissions already filtered !IsDeleted at DB level)
        var rolePermissions = activeRoles.SelectMany(ar => ar.Role.RolePermissions).ToList();

        // Get primary role using Priority (higher = more important)
        var primaryAdminRole = activeRoles
            .Where(ar => ar.TenantId.HasValue)
            .OrderByDescending(ar => ar.Role.Priority)
            .FirstOrDefault();

        // Primary source: AdminRole.TenantId (role-scoped tenant)
        // Fallback: Admin.TenantId (for admins created before the TenantId fix)
        var tenantId = primaryAdminRole?.TenantId ?? admin.TenantId;

        var isSystemProtectedAdmin =
            admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null;

        // Defense-in-depth: For tenant-scoped admins, enforce strict tenant entitlement intersection.
        // A tenant-scoped admin cannot possess permissions beyond what their tenant is entitled to.
        // If tenant has no permissions (empty or null), effective permissions evaluate to empty (fail closed).
        if (tenantId.HasValue && !isSystemProtectedAdmin)
        {
            var allowedPermissionIds =
                admin
                    .Tenant?.TenantPermissions?.Where(tp => !tp.IsDeleted && tp.IsActive)
                    .Select(tp => tp.PermissionId)
                    .ToHashSet()
                ?? [];

            rolePermissions = rolePermissions
                .Where(rp => allowedPermissionIds.Contains(rp.PermissionId))
                .ToList();
        }

        var permissionSet = rolePermissions
            .Select(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (admin.ActiveDelegatedPermissions is { Count: > 0 })
        {
            HashSet<string>? tenantAllowedCodes =
                tenantId.HasValue && !isSystemProtectedAdmin
                    ? (
                        admin
                            .Tenant?.TenantPermissions?.Where(tp =>
                                !tp.IsDeleted
                                && tp.IsActive
                                && tp.Permission != null
                                && !tp.Permission.PlatformOnly
                            )
                            .Select(tp => $"{tp.Permission!.Resource}.{tp.Permission.Action}")
                            .ToHashSet(StringComparer.OrdinalIgnoreCase)
                        ?? []
                    )
                    : null;

            foreach (var delegated in admin.ActiveDelegatedPermissions)
            {
                if (
                    !string.IsNullOrWhiteSpace(delegated)
                    && delegated != "*"
                    && !delegated.EndsWith(".*", StringComparison.Ordinal)
                )
                {
                    var trimmed = delegated.Trim();
                    if (tenantAllowedCodes != null && !tenantAllowedCodes.Contains(trimmed))
                    {
                        continue;
                    }

                    permissionSet.Add(trimmed);
                }
            }
        }

        AdminPermissionCache.RecordDelegationBoundary(admin.Id, admin.NearestDelegationBoundaryUtc);

        var permissions = permissionSet.ToList();
        // For hierarchy path, find highest priority role with InheritToChildren = true
        string? hierarchyPath = null;
        var hierarchyRole = activeRoles
            .Where(ar => ar.InheritToChildren && ar.Tenant != null)
            .OrderByDescending(ar => ar.Role.Priority)
            .FirstOrDefault();

        if (hierarchyRole?.Tenant != null)
        {
            hierarchyPath = hierarchyRole.Tenant.HierarchyPath;
        }

        // Extract restricted fields for field-level security (from role-level assignments)
        var restrictedFields = activeRoles
            .SelectMany(ar => ar.Role.RolePermissions)
            .Where(rp => !string.IsNullOrEmpty(rp.RestrictedFieldsJson))
            .GroupBy(rp => rp.Permission.Resource.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g =>
                    g.SelectMany(rp => ParseRestrictedFields(rp.RestrictedFieldsJson))
                        .Distinct()
                        .ToList()
            );

        // ─── Merge Group-Level Restrictions (Additive / Union) ──────
        // Group restrictions are stored on admin.GroupRestrictions by GetWithRolesAsync.
        // They UNION with role-level restrictions — never override or reduce.
        if (admin.GroupRestrictions?.Count > 0)
        {
            foreach (var (permissionCode, restrictedFieldsJson) in admin.GroupRestrictions)
            {
                // Extract resource from permission code (e.g., "admins.view" -> "admins")
                var key = permissionCode.Split('.')[0].ToLowerInvariant();
                var fields = ParseRestrictedFields(restrictedFieldsJson).ToList();

                if (fields.Count == 0)
                    continue;

                if (restrictedFields.TryGetValue(key, out var existing))
                {
                    // Union: add new fields that aren't already restricted
                    var merged = existing.Union(fields).Distinct().ToList();
                    restrictedFields[key] = merged;
                }
                else
                {
                    restrictedFields[key] = fields;
                }
            }
        }

        // Extract permission scope overrides
        var permissionScopes = activeRoles
            .SelectMany(ar => ar.Role.RolePermissions)
            .Where(rp => !string.IsNullOrEmpty(rp.ScopeOverride))
            .GroupBy(rp =>
                $"{rp.Permission.Resource.ToLowerInvariant()}.{rp.Permission.Action.ToLowerInvariant()}"
            )
            .ToDictionary(
                g => g.Key,
                g => GetWidestScope(g.Select(rp => rp.ScopeOverride!).ToList())
            );

        return new TokenGenerationModel(
            Roles: roles,
            Permissions: permissions,
            TenantId: tenantId,
            HierarchyPath: hierarchyPath,
            RestrictedFields: restrictedFields,
            PermissionScopes: permissionScopes,
            IsSystemProtectedAdmin: admin.IsProtected
                && admin.IsSuperAdmin
                && admin.TenantId == null
        );
    }

    /// <summary>
    /// Parse restricted fields from JSON string
    /// </summary>
    private static IEnumerable<string> ParseRestrictedFields(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return [];

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Determines the "widest" scope when multiple scopes are assigned.
    /// Scope hierarchy: all_tenants > hierarchy > own_tenant > own
    /// Supports alias: "all" maps to "all_tenants" for backward compatibility.
    /// </summary>
    private static string GetWidestScope(List<string> scopes)
    {
        var scopePriority = new Dictionary<string, int>
        {
            ["own"] = 1,
            ["own_tenant"] = 2,
            ["hierarchy"] = 3,
            ["all_tenants"] = 4,
            ["all"] = 4, // Alias for backward compatibility
            ["global"] = 4, // Alias for backward compatibility
        };

        return scopes
                .Select(s => s?.Trim())
                .Where(s => !string.IsNullOrEmpty(s))
                .OrderByDescending(s =>
                    scopePriority.TryGetValue(s!.ToLowerInvariant(), out var p) ? p : 0
                )
                .FirstOrDefault()
            ?? "own_tenant";
    }
}
