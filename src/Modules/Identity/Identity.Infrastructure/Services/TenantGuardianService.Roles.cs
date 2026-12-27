using Core.Application.Common;
using Core.Domain.Entities;
using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Role deletion, permission-escalation validation, and super-user flag recalculation for <see cref="TenantGuardianService"/>.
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

        if (role.IsTenantSuperUser)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianRoleDeleteBlocked,
                "Role",
                roleId,
                "Super user role",
                role.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_SUPERUSER_ROLE",
                "Cannot delete the super user role. It is required for tenant operation.",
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
                $"Cannot modify permissions of {role.NameEn}. This is a protected super user role.",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task RecalculateLastSuperUserFlags(Guid? tenantId, CancellationToken ct = default)
    {
        using var rlsScope = BeginGuardianWriteScope(
            "TenantGuardianService.RecalculateLastSuperUserFlags"
        );
        _logger.LogDebug("Recalculating IsLastSuperUserInTenant for tenant {TenantId}", tenantId);

        var superUsers = await _db
            .Users.IgnoreQueryFilters()
            .Where(new UserByTenantSpec(tenantId))
            .Where(new ActiveAndNotDeletedSpec<global::Identity.Domain.Entities.User>())
            .Where(new UserWithSuperUserRoleSpec())
            .Where(a =>
                a.UserRoles.Any(ar =>
                    !ar.IsDeleted
                    && ar.Role != null
                    && !ar.Role.IsDeleted
                    && ar.Role.IsTenantSuperUser
                )
            )
            .ToListAsync(ct);

        var isLast = superUsers.Count == 1;

        foreach (var user in superUsers)
            user.IsLastSuperUserInTenant = isLast;

        var superUserIds = superUsers.Select(s => s.Id).ToList();
        await _db
            .Users.IgnoreQueryFilters()
            .Where(new UserByTenantSpec(tenantId))
            .Where(a => !a.IsDeleted && !superUserIds.Contains(a.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsLastSuperUserInTenant, false), ct);

        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "IsLastSuperUserInTenant recalculated. SuperUser count: {Count}, IsLast: {IsLast}",
            superUsers.Count,
            isLast
        );
    }
}
