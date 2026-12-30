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
/// Provides validation checks and recalculation of last-super-user flags.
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
    public async Task<Result> ValidateUserDeletion(Guid userId, CancellationToken ct = default)
    {
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.ValidateUserDeletion");
        var user = await _db
            .Users.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == userId && !a.IsDeleted, ct);

        if (user == null)
            return Error.NotFound("GUARDIAN_USER_NOT_FOUND", "User not found");

        if (user.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserDeleteBlocked,
                "User",
                userId,
                "Protected user",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_USER",
                "Cannot delete protected super user. This user is required for tenant operation.",
                ErrorType.Forbidden
            );
        }

        if (user.IsLastSuperUserInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserDeleteBlocked,
                "User",
                userId,
                "Last super user",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERUSER",
                "Cannot delete the last super user in this tenant. At least one super user must remain.",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateUserTransfer(
        Guid userId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.ValidateUserTransfer");
        var user = await _db
            .Users.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == userId && !a.IsDeleted, ct);

        if (user == null)
            return Error.NotFound("GUARDIAN_USER_NOT_FOUND", "User not found");

        if (user.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserTransferBlocked,
                "User",
                userId,
                "Protected user",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_USER",
                "Cannot transfer protected super user",
                ErrorType.Forbidden
            );
        }

        if (user.IsLastSuperUserInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserTransferBlocked,
                "User",
                userId,
                "Last super user",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERUSER",
                "Cannot transfer the last super user out of this tenant",
                ErrorType.Forbidden
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateUserRoleRemoval(
        Guid userId,
        Guid roleId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginGuardianReadScope(
            "TenantGuardianService.ValidateUserRoleRemoval"
        );
        var userInfo = await _db
            .Users.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(a => a.Id == userId && !a.IsDeleted)
            .Select(a => new
            {
                a.IsLastSuperUserInTenant,
                HasOtherSuperUserRole = a.UserRoles.Any(ar =>
                    !ar.IsDeleted
                    && ar.RoleId != roleId
                    && ar.Role != null
                    && !ar.Role.IsDeleted
                    && ar.Role.IsTenantSuperUser
                ),
            })
            .FirstOrDefaultAsync(ct);

        if (userInfo == null)
            return Error.NotFound("GUARDIAN_USER_NOT_FOUND", "User not found");

        var isTenantSuperUserRole = await _db
            .Roles.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(r => r.Id == roleId && !r.IsDeleted)
            .Select(r => (bool?)r.IsTenantSuperUser)
            .FirstOrDefaultAsync(ct);

        if (isTenantSuperUserRole == null)
            return Error.NotFound("GUARDIAN_ROLE_NOT_FOUND", "Role not found");

        if (!isTenantSuperUserRole.Value)
            return Result.Success();

        if (!userInfo.HasOtherSuperUserRole && userInfo.IsLastSuperUserInTenant)
            return new Error(
                "GUARDIAN_LAST_SUPERUSER",
                "Cannot remove super user role from the last super user in tenant",
                ErrorType.Forbidden
            );

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result> ValidateUserDeactivation(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginGuardianReadScope(
            "TenantGuardianService.ValidateUserDeactivation"
        );
        var user = await _db
            .Users.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == userId && !a.IsDeleted, ct);

        if (user == null)
            return Error.NotFound("GUARDIAN_USER_NOT_FOUND", "User not found");

        if (user.IsProtected)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserDeactivateBlocked,
                "User",
                userId,
                "Protected user cannot be deactivated",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_PROTECTED_USER",
                "Protected user cannot be deactivated",
                ErrorType.Forbidden
            );
        }

        if (user.IsLastSuperUserInTenant)
        {
            await LogGuardianBlockedAction(
                AuditEventTypes.GuardianUserDeactivateBlocked,
                "User",
                userId,
                "Last super user",
                user.TenantId,
                ct
            );
            return new Error(
                "GUARDIAN_LAST_SUPERUSER",
                "Cannot deactivate the last active super user in tenant",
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
