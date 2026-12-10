using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Verifies that an operational scope target of kind <c>Site</c> exists, is active, is not deleted,
/// and belongs to the specified tenant.
/// </summary>
public sealed class SiteOperationalScopeOwnershipVerifier : IOperationalScopeTargetOwnershipVerifier
{
    private readonly OrganizationCoreDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="SiteOperationalScopeOwnershipVerifier"/>.
    /// </summary>
    public SiteOperationalScopeOwnershipVerifier(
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
        if (!string.Equals(targetKind, "Site", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "SiteOperationalScopeOwnershipVerifier.Verify"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "SiteOperationalScopeOwnershipVerifier.Verify"
            );

        var owned = await _db
            .Sites.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                s => s.Id == targetId && s.TenantId == tenantId && s.IsActive && !s.IsDeleted,
                ct
            );

        return owned
            ? new OperationalScopeTargetOwnershipResult(
                true,
                new OperationalScopeTarget(targetId, Guid.Empty, Guid.Empty)
            )
            : new OperationalScopeTargetOwnershipResult(false);
    }
}
