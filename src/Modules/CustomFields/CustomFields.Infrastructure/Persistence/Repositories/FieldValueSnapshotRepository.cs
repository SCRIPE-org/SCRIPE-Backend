using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// See <see cref="IFieldValueSnapshotRepository"/> for why both reads ignore the tenant filter and why
/// there is no third read.
/// </summary>
public sealed class FieldValueSnapshotRepository
    : Repository<FieldValueSnapshot, Guid>,
        IFieldValueSnapshotRepository
{
    public FieldValueSnapshotRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldValueSnapshot>> GetByJobRunIgnoringTenantAsync(
        Guid jobRunId,
        CancellationToken ct = default
    )
    {
        if (jobRunId == Guid.Empty)
        {
            // An empty run id would otherwise match nothing and read as "this run had no snapshots",
            // which a rollback would report as a successful no-op. Refusing to query is the honest
            // answer to a caller that has not told us which run to undo.
            return [];
        }

        return await AsQueryableIgnoreFilters()
            .Where(s => s.JobRunId == jobRunId)
            .OrderBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldValueSnapshot>> GetExpiredIgnoringTenantAsync(
        DateTime asOfUtc,
        int take,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(s => s.ExpiresAtUtc <= asOfUtc)
            .OrderBy(s => s.ExpiresAtUtc)
            .Take(take)
            .ToListAsync(ct);
    }
}
