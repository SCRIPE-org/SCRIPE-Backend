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
    public TokenGenerationModel ExtractTokenData(Admin admin)
    {
        var activeRoles = admin
            .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
            .ToList();

        // Extract role codes
        var roles = activeRoles.Select(ar => ar.Role.Code).Distinct().ToList();

        // Extract permissions
        // NOTE: Must filter RolePermissions by !IsDeleted because GetWithRolesAsync
        // uses IgnoreQueryFilters() which disables the soft-delete filter on ALL entities
        var permissions = activeRoles
            .SelectMany(ar => ar.Role.RolePermissions.Where(rp => !rp.IsDeleted))
            .Select(rp => $"{rp.Permission.Resource}.{rp.Permission.Action}")
            .Distinct()
            .ToList();

        // Get primary role using Priority (higher = more important)
        var primaryAdminRole = activeRoles
            .Where(ar => ar.TenantId.HasValue)
            .OrderByDescending(ar => ar.Role.Priority)
            .FirstOrDefault();

        var tenantId = primaryAdminRole?.TenantId;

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

        // Extract restricted fields for field-level security
        // Same IsDeleted filter needed here
        var restrictedFields = activeRoles
            .SelectMany(ar => ar.Role.RolePermissions.Where(rp => !rp.IsDeleted))
            .Where(rp => !string.IsNullOrEmpty(rp.RestrictedFieldsJson))
            .GroupBy(rp => rp.Permission.Resource.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g =>
                    g.SelectMany(rp => ParseRestrictedFields(rp.RestrictedFieldsJson))
                        .Distinct()
                        .ToList()
            );

        // Extract permission scope overrides
        // Same IsDeleted filter needed here
        var permissionScopes = activeRoles
            .SelectMany(ar => ar.Role.RolePermissions.Where(rp => !rp.IsDeleted))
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
            PermissionScopes: permissionScopes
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
