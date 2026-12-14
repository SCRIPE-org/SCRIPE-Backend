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
            .AsNoTracking()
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

    public async Task<int> ExpireRunsForFieldIgnoringTenantAsync(
        Guid fieldDefinitionId,
        Guid activeJobRunId,
        DateTime utcNow,
        CancellationToken ct = default
    )
    {
        var normalizedNow =
            utcNow.Kind == DateTimeKind.Utc
                ? utcNow
                : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

        if (Context.Database.IsRelational())
        {
            // Conditional set-based update: rows concurrently purged by FieldValueSnapshotPurgeJob
            // simply match zero rows instead of raising a spurious DbUpdateConcurrencyException,
            // and CapturedAtUtc <= normalizedNow prevents an older run from expiring a newer run.
            return await AsQueryableIgnoreFilters()
                .Where(s =>
                    s.FieldDefinitionId == fieldDefinitionId
                    && s.JobRunId != activeJobRunId
                    && s.CapturedAtUtc <= normalizedNow
                    && s.ExpiresAtUtc > normalizedNow
                    && !s.IsDeleted
                )
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAtUtc, normalizedNow), ct);
        }

        var stale = await AsQueryableIgnoreFilters()
            .Where(s =>
                s.FieldDefinitionId == fieldDefinitionId
                && s.JobRunId != activeJobRunId
                && s.CapturedAtUtc <= normalizedNow
                && s.ExpiresAtUtc > normalizedNow
            )
            .ToListAsync(ct);

        foreach (var snapshot in stale)
        {
            snapshot.ExpiresAtUtc = normalizedNow;
            Update(snapshot);
        }

        if (stale.Count > 0)
        {
            await Context.SaveChangesAsync(ct);
        }

        return stale.Count;
    }

    public async Task<bool> HasNewerRunForFieldIgnoringTenantAsync(
        Guid fieldDefinitionId,
        Guid jobRunId,
        DateTime asOfCapturedAtUtc,
        CancellationToken ct = default
    )
    {
        var normalizedCaptured =
            asOfCapturedAtUtc.Kind == DateTimeKind.Utc
                ? asOfCapturedAtUtc
                : DateTime.SpecifyKind(asOfCapturedAtUtc, DateTimeKind.Utc);

        return await AsNoTrackingIgnoreFilters()
            .AnyAsync(
                s =>
                    s.FieldDefinitionId == fieldDefinitionId
                    && s.JobRunId != jobRunId
                    && s.CapturedAtUtc > normalizedCaptured,
                ct
            );
    }
}
