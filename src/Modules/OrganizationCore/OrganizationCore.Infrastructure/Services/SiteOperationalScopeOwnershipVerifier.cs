using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Verifies that an operational scope target of kind <c>Site</c> exists, is not deleted,
/// and belongs to the specified tenant.
/// </summary>
public sealed class SiteOperationalScopeOwnershipVerifier : IOperationalScopeTargetOwnershipVerifier
{
    private readonly OrganizationCoreDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="SiteOperationalScopeOwnershipVerifier"/>.
    /// </summary>
    public SiteOperationalScopeOwnershipVerifier(OrganizationCoreDbContext db)
    {
        _db = db;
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

        var owned = await _db
            .Sites.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(s => s.Id == targetId && s.TenantId == tenantId && !s.IsDeleted, ct);

        return owned
            ? new OperationalScopeTargetOwnershipResult(
                true,
                new OperationalScopeTarget(targetId, Guid.Empty, Guid.Empty)
            )
            : new OperationalScopeTargetOwnershipResult(false);
    }
}
