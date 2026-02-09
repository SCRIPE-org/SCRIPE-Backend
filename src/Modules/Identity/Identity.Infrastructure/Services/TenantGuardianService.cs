using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Guardian service implementation for tenant protection rules.
/// Provides both validation and cached flag management.
/// </summary>
public class TenantGuardianService : ITenantGuardianService
{
    private readonly IdentityDbContext _db;
    private readonly ILogger<TenantGuardianService> _logger;
    private readonly IAuditService _auditService;

    public TenantGuardianService(
        IdentityDbContext db,
        ILogger<TenantGuardianService> logger,
        IAuditService auditService
    )
    {
        _db = db;
        _logger = logger;
        _auditService = auditService;
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAdminDeletion(Guid adminId, CancellationToken ct = default)
    {
        var admin = await _db
            .Admins.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return new Error("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        // Rule A-006: System super admin cannot be touched
        if (admin.IsSuperAdmin)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeleteBlocked,
                "Admin",
                adminId,
                "System super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_SYSTEM_SUPERADMIN",
                "Cannot delete the system super admin",
                ErrorType.Forbidden
            );
        }

        // Rule A-001: Protected admin cannot be deleted
        if (admin.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeleteBlocked,
                "Admin",
                adminId,
                "Protected admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_ADMIN",
                "Cannot delete protected super admin. This admin is required for tenant operation.",
                ErrorType.Forbidden
            );
        }

        // Rule A-002: Last super admin in tenant cannot be deleted
        if (admin.IsLastSuperAdminInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeleteBlocked,
                "Admin",
                adminId,
                "Last super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERADMIN",
                "Cannot delete the last super admin in this tenant. At least one super admin must remain.",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAdminTransfer(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        var admin = await _db
            .Admins.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return new Error("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        // Rule A-006: System super admin cannot be touched
        if (admin.IsSuperAdmin)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminTransferBlocked,
                "Admin",
                adminId,
                "System super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_SYSTEM_SUPERADMIN",
                "Cannot transfer the system super admin",
                ErrorType.Forbidden
            );
        }

        // Rule A-001: Protected admin cannot be transferred
        if (admin.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminTransferBlocked,
                "Admin",
                adminId,
                "Protected admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_ADMIN",
                "Cannot transfer protected super admin",
                ErrorType.Forbidden
            );
        }

        // Rule A-003: Last super admin cannot be transferred out
        if (admin.IsLastSuperAdminInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminTransferBlocked,
                "Admin",
                adminId,
                "Last super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERADMIN",
                "Cannot transfer the last super admin out of this tenant",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAdminRoleRemoval(
        Guid adminId,
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var admin = await _db
            .Admins.AsNoTracking()
            .Include(a => a.AdminRoles)
            .ThenInclude(ar => ar.Role)
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return new Error("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        var role = await _db
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roleId && !r.IsDeleted, ct);

        if (role == null)
            return new Error("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        // Check if this role is the tenant super admin role
        if (!role.IsTenantSuperAdmin)
            return Result.Success(); // Removing non-super-admin role is always allowed

        // Rule A-004: Check if admin would no longer have any super admin role
        var hasSuperAdminRole = admin
            .AdminRoles.Where(ar => !ar.IsDeleted && ar.RoleId != roleId)
            .Any(ar => ar.Role?.IsTenantSuperAdmin == true);

        if (!hasSuperAdminRole && admin.IsLastSuperAdminInTenant)
            return new Error(
                "GUARDIAN_LAST_SUPERADMIN",
                "Cannot remove super admin role from the last super admin in tenant",
                ErrorType.Forbidden
            );

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAdminDeactivation(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var admin = await _db
            .Admins.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return new Error("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        // Rule A-006: System super admin cannot be deactivated
        if (admin.IsSuperAdmin)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeactivateBlocked,
                "Admin",
                adminId,
                "System super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_SYSTEM_SUPERADMIN",
                "Cannot deactivate the system super admin",
                ErrorType.Forbidden
            );
        }

        // Rule A-005: Last active super admin cannot be deactivated
        if (admin.IsLastSuperAdminInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeactivateBlocked,
                "Admin",
                adminId,
                "Last super admin",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERADMIN",
                "Cannot deactivate the last active super admin in tenant",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateRoleDeletion(Guid roleId, CancellationToken ct = default)
    {
        var role = await _db
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roleId && !r.IsDeleted, ct);

        if (role == null)
            return new Error("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        // Rule R-005: Non-deletable roles cannot be deleted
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

        // Rule R-001: Super admin role cannot be deleted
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

        // Rule R-003: Default role cannot be deleted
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
        var role = await _db
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roleId && !r.IsDeleted, ct);

        if (role == null)
            return new Error("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        // Rule R-002: Permission-locked roles cannot be modified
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
        _logger.LogDebug("Recalculating IsLastSuperAdminInTenant for tenant {TenantId}", tenantId);

        // Get all active admins in tenant who have a super admin role
        var superAdmins = await _db
            .Admins.Where(a => a.TenantId == tenantId)
            .Where(a => !a.IsDeleted && a.IsActive)
            .Where(a =>
                a.AdminRoles.Any(ar =>
                    !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperAdmin
                )
            )
            .ToListAsync(ct);

        var isLast = superAdmins.Count == 1;

        // Update flags for super admins
        foreach (var admin in superAdmins)
        {
            admin.IsLastSuperAdminInTenant = isLast;
        }

        // Clear flag for non-super-admin admins in the same tenant
        await _db
            .Admins.Where(a => a.TenantId == tenantId)
            .Where(a => !superAdmins.Select(s => s.Id).Contains(a.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsLastSuperAdminInTenant, false), ct);

        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "IsLastSuperAdminInTenant recalculated. SuperAdmin count: {Count}, IsLast: {IsLast}",
            superAdmins.Count,
            isLast
        );
    }

    /// <summary>
    /// Logs a guardian blocked action to audit trail.
    /// </summary>
    private async Task LogGuardianBlockedAction(
        string eventType,
        string entityType,
        Guid entityId,
        string reason,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        try
        {
            await _auditService.LogSecurityEventAsync(
                eventType,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        EntityType = entityType,
                        EntityId = entityId.ToString(),
                        TenantId = tenantId?.ToString(),
                        Reason = reason,
                        BlockedAt = DateTime.UtcNow,
                    }
                ),
                ct
            );

            _logger.LogWarning(
                "Guardian blocked action: {EventType} on {EntityType} {EntityId}. Reason: {Reason}",
                eventType,
                entityType,
                entityId,
                reason
            );
        }
        catch (Exception ex)
        {
            // Don't fail the operation if audit logging fails
            _logger.LogError(ex, "Failed to log guardian audit event: {EventType}", eventType);
        }
    }
}
