using Core.Domain.Specifications;
using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// Batched AsNoTracking read helpers for <see cref="CrmOpportunityRepository"/>.
/// </summary>
public partial class CrmOpportunityRepository
{
    public async Task<IReadOnlyDictionary<Guid, CrmOpportunity>?> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
            return new Dictionary<Guid, CrmOpportunity>();

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, CrmOpportunity>();

        var result = new Dictionary<Guid, CrmOpportunity>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .Opportunities.AsNoTracking()
                .Where(new NotDeletedSpec<CrmOpportunity>())
                .Where(x => batch.Contains(x.Id))
                .ToListAsync(ct);

            foreach (var row in chunkRows)
                result.TryAdd(row.Id, row);
        }

        return result;
    }
}
