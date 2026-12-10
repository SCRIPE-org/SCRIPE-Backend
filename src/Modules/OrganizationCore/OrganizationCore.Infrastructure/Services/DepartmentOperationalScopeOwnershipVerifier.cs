using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Verifies that an operational scope target of kind <c>Department</c> exists, is active,
/// is not soft-deleted, and belongs to the specified tenant.
/// </summary>
public sealed class DepartmentOperationalScopeOwnershipVerifier
    : IOperationalScopeTargetOwnershipVerifier
{
    private readonly OrganizationCoreDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    public DepartmentOperationalScopeOwnershipVerifier(
        OrganizationCoreDbContext db,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<OperationalScopeTargetOwnershipResult?> VerifyAsync(
        Guid tenantId,
        string targetKind,
        Guid targetId,
        CancellationToken ct = default
    )
    {
        if (!string.Equals(targetKind, "Department", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "DepartmentOperationalScopeOwnershipVerifier.Verify"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "DepartmentOperationalScopeOwnershipVerifier.Verify"
            );

        var owned = await _db
            .Departments.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                d => d.Id == targetId && d.TenantId == tenantId && d.IsActive && !d.IsDeleted,
                ct
            );

        return owned
            ? new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null)
            : new OperationalScopeTargetOwnershipResult(false);
    }
}
