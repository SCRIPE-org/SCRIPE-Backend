using Core.Application.Common;
using Core.Domain.Entities;
using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Role deletion, permission-escalation validation, and super-admin flag recalculation for <see cref="TenantGuardianService"/>.
/// </summary>
public partial class TenantGuardianService
{
    /// <inheritdoc />
    public async Task<Result> ValidateRoleDeletion(Guid roleId, CancellationToken ct = default)
    {
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.ValidateRoleDeletion");
        var role = await _db
            .Roles.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == roleId && !r.IsDeleted, ct);

        if (role == null)
            return Error.NotFound("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        if (!role.IsDeletable)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianRoleDeleteBlocked,
                "Role",
                roleId,
                "Non-deletable role",
                role.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_ROLE",
                "This role is marked as non-deletable and cannot be removed",
                ErrorType.Forbidden
            );
        }

        if (role.IsTenantSuperAdmin)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianRoleDeleteBlocked,
                "Role",
                roleId,
                "Super admin role",
                role.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_SUPERADMIN_ROLE",
                "Cannot delete the super admin role. It is required for tenant operation.",
                ErrorType.Forbidden
            );
        }

        if (role.IsDefaultRole)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianRoleDeleteBlocked,
                "Role",
                roleId,
                "Default role",
                role.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_DEFAULT_ROLE",
                "Cannot delete the default role. It is required for new users.",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateRolePermissionChange(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginGuardianReadScope(
            "TenantGuardianService.ValidateRolePermissionChange"
        );
        var role = await _db
            .Roles.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == roleId && !r.IsDeleted, ct);

        if (role == null)
            return Error.NotFound("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        if (role.IsPermissionLocked)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianRolePermissionBlocked,
                "Role",
                roleId,
                $"Locked role: {role.NameEn}",
                role.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LOCKED_ROLE",
                $"Cannot modify permissions of {role.NameEn}. This is a protected super admin role.",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task RecalculateLastSuperAdminFlags(Guid? tenantId, CancellationToken ct = default)
    {
        using var rlsScope = BeginGuardianWriteScope(
            "TenantGuardianService.RecalculateLastSuperAdminFlags"
        );
        _logger.LogDebug("Recalculating IsLastSuperAdminInTenant for tenant {TenantId}", tenantId);

        var superAdmins = await _db
            .Users.IgnoreQueryFilters()
            .Where(new AdminByTenantSpec(tenantId))
            .Where(new ActiveAndNotDeletedSpec<global::Identity.Domain.Entities.User>())
            .Where(new AdminWithSuperAdminRoleSpec())
            .Where(a =>
                a.AdminRoles.Any(ar =>
                    !ar.IsDeleted
                    && ar.Role != null
                    && !ar.Role.IsDeleted
                    && ar.Role.IsTenantSuperAdmin
                )
            )
            .ToListAsync(ct);

        var isLast = superAdmins.Count == 1;

        foreach (var admin in superAdmins)
            admin.IsLastSuperAdminInTenant = isLast;

        var superAdminIds = superAdmins.Select(s => s.Id).ToList();
        await _db
            .Users.IgnoreQueryFilters()
            .Where(new AdminByTenantSpec(tenantId))
            .Where(a => !a.IsDeleted && !superAdminIds.Contains(a.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsLastSuperAdminInTenant, false), ct);

        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "IsLastSuperAdminInTenant recalculated. SuperAdmin count: {Count}, IsLast: {IsLast}",
            superAdmins.Count,
            isLast
        );
    }
}
