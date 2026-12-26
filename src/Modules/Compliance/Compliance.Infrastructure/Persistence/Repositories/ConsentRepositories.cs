using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for consent processing purposes governed by regulatory frameworks.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the ConsentPurposeRepository type.
/// </summary>
public class ConsentPurposeRepository(ComplianceDbContext context)
    : Repository<ConsentPurpose, Guid>(context),
        IConsentPurposeRepository
{
    /// <summary>
    /// Retrieves all active consent purposes registered under a specific regulation profile.
    /// </summary>
    /// <param name="regulationProfileId">The unique identifier of the parent regulation profile.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of active consent purpose entities ordered by key.</returns>
    public async Task<List<ConsentPurpose>> GetByRegulationAsync(
        Guid regulationProfileId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(p => p.RegulationProfileId == regulationProfileId && p.IsActive)
            .OrderBy(p => p.Key)
            .ToListAsync(ct);

    /// <summary>
    /// Retrieves a specific consent purpose by its programmatic key and parent regulation profile ID.
    /// </summary>
    /// <param name="key">The programmatic key of the purpose.</param>
    /// <param name="regulationProfileId">The unique identifier of the parent regulation profile.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching consent purpose entity, or null if not found.</returns>
    public async Task<ConsentPurpose?> GetByKeyAsync(
        string key,
        Guid regulationProfileId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Key == key && p.RegulationProfileId == regulationProfileId,
                ct
            );
}

/// <summary>
/// Repository implementation managing immutable audit logs of recorded consent actions.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the ConsentRecordRepository type.
/// </summary>
public class ConsentRecordRepository(ComplianceDbContext context)
    : Repository<ConsentRecord, Guid>(context),
        IConsentRecordRepository
{
    /// <summary>
    /// Appends multiple consent action records in a single database roundtrip.
    /// </summary>
    /// <param name="records">The consent records to persist.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task BulkInsertAsync(
        IEnumerable<ConsentRecord> records,
        CancellationToken ct = default
    )
    {
        await context.Set<ConsentRecord>().AddRangeAsync(records, ct);
    }

    /// <summary>
    /// Retrieves the chronological audit history of consent events for a specific data subject.
    /// </summary>
    /// <param name="subjectId">The unique identifier of the data subject.</param>
    /// <param name="subjectType">The classification type of the subject.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of consent event records ordered with newest first.</returns>
    public async Task<List<ConsentRecord>> GetHistoryAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(r => r.SubjectId == subjectId && r.SubjectType == subjectType)
            .OrderByDescending(r => r.RecordedAt)
            .ToListAsync(ct);
}

/// <summary>
/// Repository implementation managing current active consent states and opt-in snapshots.
/// Keyed by SubjectId and PurposeId to track latest action and version.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the ConsentSnapshotRepository type.
/// </summary>
public class ConsentSnapshotRepository(ComplianceDbContext context)
    : Repository<ConsentSnapshot, Guid>(context),
        IConsentSnapshotRepository
{
    /// <summary>
    /// Retrieves all active consent snapshots recorded for a data subject across purposes.
    /// </summary>
    /// <param name="subjectId">The unique identifier of the data subject.</param>
    /// <param name="subjectType">The classification type of the subject.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of consent snapshots for the subject.</returns>
    public async Task<List<ConsentSnapshot>> GetBySubjectAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(s => s.SubjectId == subjectId && s.SubjectType == subjectType)
            .ToListAsync(ct);

    /// <summary>
    /// Inserts or updates a data subject consent snapshot for a given purpose.
    /// </summary>
    /// <param name="snapshot">The updated consent snapshot entity.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task UpsertAsync(ConsentSnapshot snapshot, CancellationToken ct = default)
    {
        var existing = await context
            .Set<ConsentSnapshot>()
            .FirstOrDefaultAsync(
                s =>
                    s.SubjectId == snapshot.SubjectId
                    && s.PurposeId == snapshot.PurposeId
                    && s.TenantId == snapshot.TenantId,
                ct
            );
        if (existing is null)
        {
            await context.Set<ConsentSnapshot>().AddAsync(snapshot, ct);
        }
        else
        {
            existing.CurrentAction = snapshot.CurrentAction;
            existing.ConsentVersion = snapshot.ConsentVersion;
            existing.RequiresReConsent = snapshot.RequiresReConsent;
            existing.LastUpdatedAt = snapshot.LastUpdatedAt;
        }
    }

    /// <summary>
    /// Aggregates opt-in counts by purpose ID for a given tenant organization.
    /// </summary>
    /// <param name="tenantId">The unique tenant organization identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Dictionary mapping purpose ID string to total granted count.</returns>
    public async Task<Dictionary<string, int>> GetOptInRatesAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var snapshots = await AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.CurrentAction == ConsentAction.Granted)
            .Select(s => s.PurposeId.ToString())
            .ToListAsync(ct);

        var result = new Dictionary<string, int>();
        foreach (var key in snapshots)
        {
            result[key] = result.TryGetValue(key, out var c) ? c + 1 : 1;
        }
        return result;
    }

    /// <summary>
    /// Identifies distinct data subject IDs whose consent requires re-acceptance due to updated policy versions.
    /// </summary>
    /// <param name="tenantId">The unique tenant organization identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of subject GUIDs requiring re-consent.</returns>
    public async Task<List<Guid>> GetSubjectsRequiringReConsentAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.RequiresReConsent)
            .Select(s => s.SubjectId)
            .Distinct()
            .ToListAsync(ct);

    /// <summary>
    /// Retrieves consent snapshots with stale policy versions across tenants for automated background maintenance.
    /// Ignores ambient tenant query filters to process all tenant rows in worker contexts.
    /// </summary>
    /// <param name="purposeId">The unique identifier of the consent purpose.</param>
    /// <param name="currentVersion">The current active version string.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of tracked consent snapshots needing re-consent flags.</returns>
    public async Task<List<ConsentSnapshot>> GetSnapshotsWithStaleVersionAsync(
        Guid purposeId,
        string currentVersion,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            "ConsentSnapshotRepository.GetSnapshotsWithStaleVersion"
        );
        return await context
            .Set<ConsentSnapshot>()
            .IgnoreQueryFilters()
            .Where(s =>
                !s.IsDeleted
                && s.PurposeId == purposeId
                && s.CurrentAction == ConsentAction.Granted
                && s.ConsentVersion != currentVersion
                && !s.RequiresReConsent
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ConsentPurposeSummaryItem>> GetPurposeSummaryAsync(
        Guid? tenantId,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var boundedTake = Math.Clamp(maxRows, 1, 5_000);
        var buckets = await AsNoTracking()
            .Where(s => !s.IsDeleted && (!tenantId.HasValue || s.TenantId == tenantId))
            .GroupBy(s => new
            {
                s.PurposeId,
                s.CurrentAction,
                s.RequiresReConsent,
            })
            .Select(g => new
            {
                g.Key.PurposeId,
                g.Key.CurrentAction,
                g.Key.RequiresReConsent,
                Count = g.Count(),
            })
            .ToListAsync(ct);

        if (buckets.Count == 0)
        {
            return [];
        }

        var purposeIds = buckets.Select(b => b.PurposeId).Distinct().ToList();
        var purposes = await context
            .Set<ConsentPurpose>()
            .AsNoTracking()
            .Where(p => purposeIds.Contains(p.Id))
            .Select(p => new
            {
                p.Id,
                p.Key,
                p.Name,
            })
            .ToDictionaryAsync(p => p.Id, ct);

        return buckets
            .GroupBy(b => b.PurposeId)
            .Select(g =>
            {
                purposes.TryGetValue(g.Key, out var info);
                return new ConsentPurposeSummaryItem(
                    PurposeId: g.Key,
                    PurposeKey: info?.Key ?? g.Key.ToString("N"),
                    PurposeName: info?.Name ?? string.Empty,
                    GrantedCount: g.Where(x => x.CurrentAction == ConsentAction.Granted)
                        .Sum(x => x.Count),
                    WithdrawnCount: g.Where(x => x.CurrentAction == ConsentAction.Withdrawn)
                        .Sum(x => x.Count),
                    RequiresReConsentCount: g.Where(x => x.RequiresReConsent).Sum(x => x.Count)
                );
            })
            .OrderBy(x => x.PurposeKey, StringComparer.OrdinalIgnoreCase)
            .Take(boundedTake)
            .ToList();
    }
}
