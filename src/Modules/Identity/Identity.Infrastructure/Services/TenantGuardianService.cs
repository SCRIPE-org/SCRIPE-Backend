using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Guardian service implementation for tenant protection rules.
/// Provides validation checks and recalculation of last-super-admin flags.
/// </summary>
public partial class TenantGuardianService : ITenantGuardianService
{
    private readonly IdentityDbContext _db;
    private readonly ILogger<TenantGuardianService> _logger;
    private readonly IAuditService _auditService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantGuardianService"/> class.
    /// </summary>
    /// <param name="db">Identity database context.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="auditService">Security audit logging service.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for cross-tenant safety invariant checks.</param>
    public TenantGuardianService(
        IdentityDbContext db,
        ILogger<TenantGuardianService> logger,
        IAuditService auditService,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _logger = logger;
        _auditService = auditService;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAdminDeletion(Guid adminId, CancellationToken ct = default)
    {
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.ValidateAdminDeletion");
        var admin = await _db
            .Admins.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return Error.NotFound("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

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
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.ValidateAdminTransfer");
        var admin = await _db
            .Admins.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return Error.NotFound("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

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
        using var rlsScope = BeginGuardianReadScope(
            "TenantGuardianService.ValidateAdminRoleRemoval"
        );
        var adminInfo = await _db
            .Admins.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(a => a.Id == adminId && !a.IsDeleted)
            .Select(a => new
            {
                a.IsLastSuperAdminInTenant,
                HasOtherSuperAdminRole = a.AdminRoles.Any(ar =>
                    !ar.IsDeleted
                    && ar.RoleId != roleId
                    && ar.Role != null
                    && !ar.Role.IsDeleted
                    && ar.Role.IsTenantSuperAdmin
                ),
            })
            .FirstOrDefaultAsync(ct);

        if (adminInfo == null)
            return Error.NotFound("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        var isTenantSuperAdminRole = await _db
            .Roles.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(r => r.Id == roleId && !r.IsDeleted)
            .Select(r => (bool?)r.IsTenantSuperAdmin)
            .FirstOrDefaultAsync(ct);

        if (isTenantSuperAdminRole == null)
            return Error.NotFound("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        if (!isTenantSuperAdminRole.Value)
            return Result.Success();

        if (!adminInfo.HasOtherSuperAdminRole && adminInfo.IsLastSuperAdminInTenant)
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
        using var rlsScope = BeginGuardianReadScope(
            "TenantGuardianService.ValidateAdminDeactivation"
        );
        var admin = await _db
            .Admins.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == adminId && !a.IsDeleted, ct);

        if (admin == null)
            return Error.NotFound("GUARDIAN_ADMIN_NOT_FOUND", "Admin not found");

        if (admin.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianAdminDeactivateBlocked,
                "Admin",
                adminId,
                "Protected admin cannot be deactivated",
                admin.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_ADMIN",
                "Protected admin cannot be deactivated",
                ErrorType.Forbidden
            );
        }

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
            _logger.LogError(ex, "Failed to log guardian audit event: {EventType}", eventType);
        }
    }
}
