using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Batched AsNoTracking read helpers for <see cref="BranchRepository"/>.
/// </summary>
public partial class BranchRepository
{
    public async Task<IReadOnlyList<Branch>?> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> branchIds,
        CancellationToken ct = default
    )
    {
        if (branchIds is null || tenantId == Guid.Empty)
        {
            return Array.Empty<Branch>();
        }

        var ids = branchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
        {
            return Array.Empty<Branch>();
        }

        var results = new List<Branch>(ids.Count);
        foreach (var batch in ids.Chunk(500))
        {
            var chunkRows = await AsNoTracking()
                .Where(b => batch.Contains(b.Id) && b.TenantId == tenantId && !b.IsDeleted)
                .ToListAsync(ct);
            results.AddRange(chunkRows);
        }

        return results;
    }
}
