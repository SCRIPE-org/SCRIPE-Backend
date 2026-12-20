using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Cascade soft-delete restoration for tenant child entities in <see cref="RecycleBinRepository"/>.
/// </summary>
public partial class RecycleBinRepository
{
    /// <inheritdoc />
    public async Task<int> CascadeRestoreTenantChildrenAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var totalRestored = 0;

        totalRestored += await _context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted && a.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, false)
                        .SetProperty(a => a.DeletedAt, (DateTime?)null)
                        .SetProperty(a => a.DeletedBy, (Guid?)null),
                ct
            );

        totalRestored += await _context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted && r.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsDeleted, false)
                        .SetProperty(r => r.DeletedAt, (DateTime?)null)
                        .SetProperty(r => r.DeletedBy, (Guid?)null),
                ct
            );

        totalRestored += await _context
            .CustomerAccounts.IgnoreQueryFilters()
            .Where(u => u.IsDeleted && u.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, false)
                        .SetProperty(u => u.DeletedAt, (DateTime?)null)
                        .SetProperty(u => u.DeletedBy, (Guid?)null),
                ct
            );

        totalRestored += await _context
            .UserGroups.IgnoreQueryFilters()
            .Where(g => g.IsDeleted && g.TenantId == tenantId)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(g => g.IsDeleted, false)
                        .SetProperty(g => g.DeletedAt, (DateTime?)null)
                        .SetProperty(g => g.DeletedBy, (Guid?)null),
                ct
            );

        return totalRestored;
    }
}
