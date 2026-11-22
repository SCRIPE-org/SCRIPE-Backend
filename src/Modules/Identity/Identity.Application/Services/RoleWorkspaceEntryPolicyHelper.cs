using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Shared security-first role authorization, permission extraction, DTO mapping, and audit logging
/// helpers for role-level per-workspace entry policy handlers.
/// </summary>
internal static class RoleWorkspaceEntryPolicyHelper
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new(
        JsonSerializerDefaults.Web
    );

    internal sealed record PolicyAuditSnapshot(
        Guid WorkspaceId,
        string WorkspaceKey,
        Guid MenuItemId,
        string? MenuItemSlug,
        bool IsEnforced
    );

    internal static async Task<Result<Role>> LoadScopedRoleAsync(
        string encryptedRoleId,
        IRoleRepository roleRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        string permissionCode,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(encryptedRoleId);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                l["entity.invalidId", new { entity = l.Entity("role") }]
            );
        }

        var role =
            await roleRepository.GetWithPermissionsAsync(decryptedId.Value, ct)
            ?? await roleRepository.GetByIdAsync(decryptedId.Value, ct)
            ?? await roleRepository.GetByIdIgnoringFiltersAsync(decryptedId.Value, ct);

        if (role is null)
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("role"));

        var accessibleTenantIds = await dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );
        if (
            accessibleTenantIds is not null
            && (!role.TenantId.HasValue || !accessibleTenantIds.Contains(role.TenantId.Value))
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("role"));
        }

        return role;
    }

    internal static async Task<bool> ExceedsCallerPriorityAsync(
        Role role,
        Guid? callerId,
        bool isSystemProtectedAdmin,
        IAdminRepository adminRepository,
        CancellationToken ct
    )
    {
        if (isSystemProtectedAdmin || !callerId.HasValue)
            return false;

        var now = DateTime.UtcNow;
        var admin = await adminRepository.GetWithRolesAsync(callerId.Value, ct);
        if (admin is null)
            return false;

        var userMinPriority = admin
            .AdminRoles.Where(ar =>
                ar.IsActive
                && !ar.IsDeleted
                && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                && ar.Role is not null
                && !ar.Role.IsDeleted
            )
            .Select(ar => ar.Role!.Priority)
            .DefaultIfEmpty(int.MaxValue)
            .Min();

        return role.Priority <= userMinPriority;
    }

    internal static HashSet<string> ExtractPermissionCodes(Role role) =>
        role
            .RolePermissions.Where(rp =>
                !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted
            )
            .Select(rp => $"{rp.Permission!.Resource}.{rp.Permission!.Action}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static async Task<List<RoleWorkspaceEntryPolicyDto>> MapToDtosAsync(
        IReadOnlyList<RoleWorkspaceEntryPolicy> policies,
        Role role,
        LandingTargetValidator? landingTargetValidator,
        CancellationToken ct
    )
    {
        if (policies.Count == 0)
            return [];

        var rolePermissionCodes = ExtractPermissionCodes(role);
        var result = new List<RoleWorkspaceEntryPolicyDto>(policies.Count);

        foreach (
            var policy in policies
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.Workspace?.SortOrder ?? int.MaxValue)
                .ThenBy(p => p.Workspace?.Key ?? string.Empty, StringComparer.OrdinalIgnoreCase)
        )
        {
            var workspace = policy.Workspace;
            var menuItem = policy.MenuItem;
            var wsKey = workspace?.Key ?? string.Empty;
            var slug = menuItem?.Slug ?? string.Empty;
            var target = string.IsNullOrWhiteSpace(slug) ? string.Empty : $"menu:{slug}";
            var isStale =
                workspace is null
                || workspace.IsDeleted
                || !workspace.IsEnabled
                || menuItem is null
                || menuItem.IsDeleted
                || !menuItem.IsActive
                || menuItem.WorkspaceId != policy.WorkspaceId
                || !LandingTargetValidator.IsValidStaticLeafHref(menuItem.Href);

            if (!isStale && landingTargetValidator is not null)
            {
                var validation = await landingTargetValidator.ValidateWorkspaceEntryForRoleAsync(
                    wsKey,
                    target,
                    role.TenantId,
                    rolePermissionCodes,
                    role.IsSystem,
                    ct
                );
                isStale = validation.IsFailure;
            }

            result.Add(
                new RoleWorkspaceEntryPolicyDto(
                    WorkspaceKey: wsKey,
                    Target: target,
                    MenuItemSlug: slug,
                    MenuItemNameEn: menuItem?.NameEn ?? slug,
                    MenuItemNameAr: menuItem?.NameAr ?? menuItem?.NameEn ?? slug,
                    Route: menuItem?.Href ?? string.Empty,
                    IsEnforced: policy.IsEnforced,
                    IsStale: isStale
                )
            );
        }

        return result;
    }

    internal static List<PolicyAuditSnapshot> BuildSnapshots(
        IEnumerable<RoleWorkspaceEntryPolicy> policies
    ) =>
        policies
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.WorkspaceId)
            .Select(p => new PolicyAuditSnapshot(
                p.WorkspaceId,
                p.Workspace?.Key ?? string.Empty,
                p.MenuItemId,
                p.MenuItem?.Slug,
                p.IsEnforced
            ))
            .ToList();

    internal static async Task AuditPolicyDiffAsync(
        IAuditService? auditService,
        ICurrentUser currentUser,
        Role role,
        string eventType,
        IReadOnlyList<PolicyAuditSnapshot> oldPolicies,
        IReadOnlyList<PolicyAuditSnapshot> newPolicies,
        CancellationToken ct
    )
    {
        if (auditService is null)
            return;

        var oldPayload = JsonSerializer.Serialize(
            new
            {
                roleId = role.Id,
                roleCode = role.Code,
                tenantId = role.TenantId,
                actorAdminId = currentUser.Id,
                impersonatorAdminId = currentUser.ImpersonatorAdminId,
                policies = oldPolicies,
            },
            AuditJsonOptions
        );

        var newPayload = JsonSerializer.Serialize(
            new
            {
                roleId = role.Id,
                roleCode = role.Code,
                tenantId = role.TenantId,
                actorAdminId = currentUser.Id,
                impersonatorAdminId = currentUser.ImpersonatorAdminId,
                policies = newPolicies,
            },
            AuditJsonOptions
        );

        await auditService.LogEntityChangeAsync(
            eventType,
            "RoleWorkspaceEntryPolicy",
            role.Id.ToString("D"),
            oldPayload,
            newPayload,
            "WorkspaceEntryPolicies",
            ct
        );
    }
}
