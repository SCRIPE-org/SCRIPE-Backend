using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Internal workspace immutability validation for <see cref="TenantGuardianService"/>.
/// </summary>
public partial class TenantGuardianService
{
    /// <inheritdoc />
    public async Task<Result> ValidateTenantDeletion(Guid tenantId, CancellationToken ct = default)
    {
        if (!await IsInternalTenantAsync(tenantId, ct))
            return Result.Success();

        await LogGuardianBlockedAction(
            AuditEventTypes.GuardianTenantDeleteBlocked,
            "Tenant",
            tenantId,
            "Internal company workspace",
            tenantId,
            ct
        );
        return Error.Forbidden(
            ErrorCodes.Forbidden,
            "Internal company workspaces cannot be deleted."
        );
    }

    /// <inheritdoc />
    public async Task<Result> ValidateTenantDeactivation(
        Guid tenantId,
        bool requestedIsActive,
        CancellationToken ct = default
    )
    {
        if (requestedIsActive || !await IsInternalTenantAsync(tenantId, ct))
            return Result.Success();

        await LogGuardianBlockedAction(
            AuditEventTypes.GuardianTenantDeactivateBlocked,
            "Tenant",
            tenantId,
            "Internal company workspace deactivation blocked",
            tenantId,
            ct
        );
        return Error.Forbidden(
            ErrorCodes.Forbidden,
            "Internal company workspaces cannot be deactivated."
        );
    }

    /// <inheritdoc />
    public async Task<Result> ValidateTenantPermissionMutation(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (!await IsInternalTenantAsync(tenantId, ct))
            return Result.Success();

        await LogGuardianBlockedAction(
            AuditEventTypes.GuardianTenantPermissionsBlocked,
            "Tenant",
            tenantId,
            "Internal company workspace permissions are immutable directly",
            tenantId,
            ct
        );
        return Error.Forbidden(
            ErrorCodes.Forbidden,
            "Internal company workspace permissions cannot be modified directly."
        );
    }

    private IDisposable BeginGuardianReadScope(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.IdentityResolution, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.IdentityResolution, operation);

    private IDisposable BeginGuardianWriteScope(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.PlatformCrossTenant, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.PlatformCrossTenant, operation);

    private async Task<bool> IsInternalTenantAsync(Guid tenantId, CancellationToken ct)
    {
        using var rlsScope = BeginGuardianReadScope("TenantGuardianService.IsInternalTenant");
        return await _db
            .Tenants.AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(t => t.Id == tenantId && t.Kind == TenantKind.Internal, ct);
    }
}
