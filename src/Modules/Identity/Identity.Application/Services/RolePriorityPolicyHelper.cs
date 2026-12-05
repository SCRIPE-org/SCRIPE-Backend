using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Shared fail-closed role priority helpers enforcing active, non-deleted, non-expired,
/// and tenant/membership-scoped role evaluation, reserved priority <c>&lt;= 0</c> blocking,
/// and 64-bit clamping during role cloning.
/// </summary>
internal static class RolePriorityPolicyHelper
{
    internal static bool IsExcludedPlatformRoleCode(string? roleCode) =>
        !string.IsNullOrWhiteSpace(roleCode)
        && (
            string.Equals(roleCode.Trim(), "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                roleCode.Trim(),
                "SYSTEM_SUPER_ADMIN",
                StringComparison.OrdinalIgnoreCase
            )
            || string.Equals(
                roleCode.Trim(),
                "PLATFORM_SUPER_ADMIN",
                StringComparison.OrdinalIgnoreCase
            )
        );

    /// <summary>
    /// Filters an administrator's role assignments down to active, non-deleted, non-expired links
    /// referencing active, non-deleted roles within the caller's active tenant scope.
    /// </summary>
    internal static IEnumerable<AdminRole> FilterScopedActiveAdminRoles(
        Admin admin,
        DateTime utcNow,
        Guid? activeTenantId = null,
        bool isSystemProtectedAdmin = false
    ) =>
        admin.AdminRoles.Where(ar =>
            ar.IsActive
            && !ar.IsDeleted
            && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > utcNow)
            && ar.Role is { IsActive: true, IsDeleted: false }
            && (
                isSystemProtectedAdmin
                || !activeTenantId.HasValue
                || !ar.TenantId.HasValue
                || ar.TenantId == activeTenantId
                || ar.InheritToChildren
            )
        );

    /// <summary>
    /// Computes the caller's highest-privilege (lowest numeric) role priority across active,
    /// non-deleted, non-expired, tenant-scoped assignments. Returns <see cref="int.MaxValue"/>
    /// when none qualify.
    /// </summary>
    internal static int GetCallerMinActiveRolePriority(
        Admin admin,
        DateTime utcNow,
        Guid? activeTenantId = null,
        bool isSystemProtectedAdmin = false
    ) =>
        FilterScopedActiveAdminRoles(admin, utcNow, activeTenantId, isSystemProtectedAdmin)
            .Select(ar => ar.Role!.Priority)
            .DefaultIfEmpty(int.MaxValue)
            .Min();

    /// <summary>
    /// Resolves target-tenant roles backing a standing <c>MembershipMode</c> context, excluding
    /// platform super-admin codes and inactive/deleted definitions.
    /// </summary>
    internal static async Task<IReadOnlyList<Role>> ResolveMembershipScopedRolesAsync(
        ICurrentUser currentUser,
        IRoleRepository? roleRepository,
        CancellationToken ct
    )
    {
        var targetTenantId = currentUser.EffectiveTenantId
            ?? currentUser.ContextTenantId
            ?? currentUser.TenantId;
        if (
            !targetTenantId.HasValue
            || targetTenantId.Value == Guid.Empty
            || roleRepository is null
        )
        {
            return [];
        }

        var codes = currentUser
            .Roles.Where(static code => !string.IsNullOrWhiteSpace(code))
            .Select(static code => code.Trim())
            .Where(static code => !IsExcludedPlatformRoleCode(code))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (codes.Count == 0)
            return [];

        var resolved = new List<Role>(codes.Count);
        foreach (var code in codes)
        {
            var role = await roleRepository.GetByCodeForTenantOrSystemAsync(
                code,
                targetTenantId.Value,
                ct
            );
            if (
                role is { IsActive: true, IsDeleted: false }
                && !IsExcludedPlatformRoleCode(role.Code)
            )
            {
                resolved.Add(role);
            }
        }

        return resolved;
    }

    /// <summary>
    /// Resolves the caller's highest-privilege active role priority, isolating standing
    /// <c>MembershipMode</c> callers strictly to target-tenant roles without reading home-tenant
    /// <see cref="Admin.AdminRoles"/>. Returns <see cref="int.MaxValue"/> when zero active/scoped
    /// roles qualify or when <paramref name="failClosedWhenCallerMissing"/> is set.
    /// </summary>
    internal static async Task<int?> ResolveCallerMinPriorityAsync(
        ICurrentUser currentUser,
        IAdminRepository? adminRepository,
        IRoleRepository? roleRepository,
        CancellationToken ct,
        bool failClosedWhenCallerMissing = false
    )
    {
        if (AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser))
            return 0;

        if (currentUser.IsMembershipContext)
        {
            var scopedRoles = await ResolveMembershipScopedRolesAsync(
                currentUser,
                roleRepository,
                ct
            );
            return scopedRoles
                .Select(static role => role.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();
        }

        if (
            adminRepository is null
            || currentUser.Id is not Guid callerId
            || callerId == Guid.Empty
        )
            return failClosedWhenCallerMissing ? int.MaxValue : null;

        var admin = await adminRepository.GetWithRolesAsync(callerId, ct);
        if (admin is null)
            return failClosedWhenCallerMissing ? int.MaxValue : null;

        var activeTenantId = currentUser.EffectiveTenantId ?? currentUser.TenantId;
        return GetCallerMinActiveRolePriority(
            admin,
            DateTime.UtcNow,
            activeTenantId,
            isSystemProtectedAdmin: false
        );
    }

    /// <summary>
    /// Clamps a candidate non-protected role priority into <c>[1, int.MaxValue]</c> using 64-bit
    /// arithmetic so <c>int.MaxValue + 1</c> never wraps to negative values.
    /// </summary>
    internal static int ClampNonProtectedPriority(long candidate) =>
        (int)Math.Clamp(candidate, 1L, int.MaxValue);

    /// <summary>
    /// Validates role creation or update priority rules for non-protected callers:
    /// blocks reserved priority <c>&lt;= 0</c>, rejects mutating a role at or above the caller's
    /// active best priority, and rejects setting a target priority at or above the caller's best
    /// priority (failing closed whenever zero active scoped roles exist).
    /// </summary>
    internal static async Task<Result> ValidateRequestedPriorityAsync(
        IAdminRepository adminRepository,
        IRoleRepository? roleRepository,
        ICurrentUser currentUser,
        int requestedPriority,
        int? existingRolePriority,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        if (AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser))
            return Result.Success();

        if (requestedPriority <= 0)
        {
            return Error.Forbidden(
                ErrorCodes.RoleInsufficientPriority,
                localizer[
                    "role.insufficientPriority",
                    new { priority = requestedPriority, minPriority = 1 }
                ]
            );
        }

        var callerMinPriority = await ResolveCallerMinPriorityAsync(
            currentUser,
            adminRepository,
            roleRepository,
            ct
        );
        if (!callerMinPriority.HasValue)
            return Result.Success();

        if (existingRolePriority.HasValue && existingRolePriority.Value <= callerMinPriority.Value)
        {
            return AccountScopePolicyHelper.Forbidden(
                localizer,
                ErrorCodes.RoleInsufficientPriority,
                "role.insufficientPriority"
            );
        }

        if (callerMinPriority.Value == int.MaxValue || requestedPriority <= callerMinPriority.Value)
        {
            var minAllowedPriority =
                callerMinPriority.Value == int.MaxValue
                    ? int.MaxValue
                    : ClampNonProtectedPriority((long)callerMinPriority.Value + 1L);

            return Error.Forbidden(
                ErrorCodes.RoleInsufficientPriority,
                localizer[
                    "role.insufficientPriority",
                    new { priority = requestedPriority, minPriority = minAllowedPriority }
                ]
            );
        }

        return Result.Success();
    }

    /// <summary>
    /// Validates cascade-admin deletion/deactivation across user-group memberships: blocks protected admins,
    /// fails closed when caller priority is unverifiable, and refuses cascading peers or superiors.
    /// </summary>
    internal static async Task<Result> ValidateCascadeAdminsAsync(
        ICollection<AdminUserGroup> memberships,
        int? callerMinPriority,
        IAdminRepository? adminRepository,
        ILocalizer localizer,
        HashSet<Guid>? checkedAdminIds,
        CancellationToken ct
    )
    {
        if (memberships.Count == 0)
            return Result.Success();

        if (memberships.Any(static m => m.Admin is { IsProtected: true }))
            return AccountScopePolicyHelper.Forbidden(localizer);

        if (
            !callerMinPriority.HasValue
            || callerMinPriority.Value == int.MaxValue
            || adminRepository is null
        )
            return AccountScopePolicyHelper.Forbidden(
                localizer,
                ErrorCodes.RoleInsufficientPriority,
                "role.insufficientPriority"
            );

        var now = DateTime.UtcNow;
        foreach (var memberId in memberships.Select(static m => m.AdminId).Distinct())
        {
            if (checkedAdminIds is not null && !checkedAdminIds.Add(memberId))
                continue;

            var memberWithRoles = await adminRepository.GetWithRolesAsync(memberId, ct);
            if (memberWithRoles is { IsProtected: true })
                return AccountScopePolicyHelper.Forbidden(localizer);

            var memberBestPriority = memberWithRoles is not null
                ? GetCallerMinActiveRolePriority(memberWithRoles, now)
                : int.MaxValue;
            if (memberBestPriority <= callerMinPriority.Value)
                return AccountScopePolicyHelper.Forbidden(
                    localizer,
                    ErrorCodes.RoleInsufficientPriority,
                    "role.insufficientPriority"
                );
        }

        return Result.Success();
    }
}
