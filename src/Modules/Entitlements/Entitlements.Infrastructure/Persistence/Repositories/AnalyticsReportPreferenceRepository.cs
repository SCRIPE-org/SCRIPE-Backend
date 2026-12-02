using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for AnalyticsReportPreference — per-admin scheduled report settings.
/// </summary>
public class AnalyticsReportPreferenceRepository : IAnalyticsReportPreferenceRepository
{
    private readonly EntitlementsDbContext _db;

    public AnalyticsReportPreferenceRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<AnalyticsReportPreference?> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsReportPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.AdminId == adminId, ct);
    }

    public async Task<IReadOnlyList<AnalyticsReportPreference>> GetByCadenceAsync(
        ReportCadence cadence,
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsReportPreferences.AsNoTracking()
            .Where(p => !p.IsDeleted && p.Cadence == cadence)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnalyticsReportPreference>> GetDueForSendingAsync(
        ReportCadence cadence,
        DateTime? lastSentBefore,
        CancellationToken ct = default
    )
    {
        var query = _db
            .AnalyticsReportPreferences.AsNoTracking()
            .Where(p => !p.IsDeleted && p.Cadence == cadence);

        if (lastSentBefore.HasValue)
        {
            query = query.Where(p => p.LastSentAt == null || p.LastSentAt < lastSentBefore.Value);
        }

        return await query.ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnalyticsReportPreference>> GetAllActiveAsync(
        CancellationToken ct = default
    )
    {
        return await _db
            .AnalyticsReportPreferences.Where(p => !p.IsDeleted && p.Cadence != ReportCadence.None)
            .ToListAsync(ct);
    }

    public async Task AddAsync(AnalyticsReportPreference preference, CancellationToken ct = default)
    {
        await _db.AnalyticsReportPreferences.AddAsync(preference, ct);
    }

    public Task UpdateAsync(AnalyticsReportPreference preference, CancellationToken ct = default)
    {
        // Tracked entity — just mark as modified
        _db.Entry(preference).State = EntityState.Modified;
        return Task.CompletedTask;
    }
}
