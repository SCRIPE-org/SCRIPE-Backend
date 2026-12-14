using Academy.Application.Abstractions;
using Academy.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IAcademyOverviewReadRepository"/> executing SQL-pushed
/// scalar counts and narrow AsNoTracking projections with Oracle-safe 500-item chunking.
/// </summary>
public sealed class AcademyOverviewReadRepository : IAcademyOverviewReadRepository
{
    private readonly AcademyDbContext _context;

    public AcademyOverviewReadRepository(AcademyDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<AcademyOfferingScopeRow>> GetOfferingsBranchAndStatusAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await _context
            .Offerings.AsNoTracking()
            .Where(o => o.TenantId == tenantId && !o.IsDeleted)
            .Select(o => new AcademyOfferingScopeRow(o.Id, o.BranchId, o.Status))
            .ToListAsync(ct);

    public async Task<int> CountActiveEnrolledAthletesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid>? scopedOfferingIds,
        CancellationToken ct = default
    )
    {
        var baseQuery = _context
            .Enrollments.AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId && !e.IsDeleted && e.Status == EnrollmentStatus.Active
            );

        if (scopedOfferingIds is null)
            return await baseQuery.Select(e => e.AthleteId).Distinct().CountAsync(ct);

        var offeringIds = scopedOfferingIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (offeringIds.Length == 0)
            return 0;

        if (offeringIds.Length <= 500)
        {
            return await baseQuery
                .Where(e => offeringIds.Contains(e.OfferingId))
                .Select(e => e.AthleteId)
                .Distinct()
                .CountAsync(ct);
        }

        var athleteIds = new HashSet<Guid>();
        foreach (var batch in offeringIds.Chunk(500))
        {
            var chunkAthletes = await baseQuery
                .Where(e => batch.Contains(e.OfferingId))
                .Select(e => e.AthleteId)
                .Distinct()
                .ToListAsync(ct);
            foreach (var id in chunkAthletes)
                athleteIds.Add(id);
        }

        return athleteIds.Count;
    }

    public async Task<int> CountPendingTrialsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid>? scopedOfferingIds,
        CancellationToken ct = default
    )
    {
        var baseQuery = _context
            .Trials.AsNoTracking()
            .Where(t =>
                t.TenantId == tenantId
                && !t.IsDeleted
                && (t.Status == TrialStatus.Requested || t.Status == TrialStatus.Scheduled)
            );

        if (scopedOfferingIds is null)
            return await baseQuery.CountAsync(ct);

        var offeringIds = scopedOfferingIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (offeringIds.Length == 0)
            return 0;

        var total = 0;
        foreach (var batch in offeringIds.Chunk(500))
        {
            total += await baseQuery.Where(t => batch.Contains(t.OfferingId)).CountAsync(ct);
        }

        return total;
    }
}
