using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Verifies that an operational scope target of kind <c>Branch</c> exists, is active,
/// is not soft-deleted, and belongs to the specified tenant.
/// </summary>
public sealed class OrganizationBranchOwnershipVerifier : IOperationalScopeTargetOwnershipVerifier
{
    private readonly OrganizationCoreDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="OrganizationBranchOwnershipVerifier"/>.
    /// </summary>
    public OrganizationBranchOwnershipVerifier(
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
        if (!string.Equals(targetKind, "Branch", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "OrganizationBranchOwnershipVerifier.Verify"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "OrganizationBranchOwnershipVerifier.Verify"
            );

        var owned = await _db
            .Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                b => b.Id == targetId && b.TenantId == tenantId && b.IsActive && !b.IsDeleted,
                ct
            );

        // Branches do not overload OperationalScopeTarget.SiteId; coordinates stay null.
        return owned
            ? new OperationalScopeTargetOwnershipResult(true, TargetCoordinates: null)
            : new OperationalScopeTargetOwnershipResult(false);
    }
}
