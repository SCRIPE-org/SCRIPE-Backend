using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository managing generated compliance assessment and audit reports.
/// Provides queries for completed report lifecycle and background generation queues.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the ComplianceReportRepository type.
/// </summary>
public class ComplianceReportRepository(ComplianceDbContext context)
    : Repository<ComplianceReport, Guid>(context),
        IComplianceReportRepository
{
    /// <inheritdoc />
    public override async Task<ComplianceReport?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await context
            .Set<ComplianceReport>()
            .Include(r => r.RegulationProfile)
            .Where(r => !r.IsDeleted)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    /// <summary>
    /// Retrieves ready compliance reports generated prior to a given expiration threshold.
    /// Used by scheduled maintenance jobs to purge expired audit documents.
    /// </summary>
    /// <param name="threshold">Timestamp cutoff for expired reports.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of expired compliance report entities.</returns>
    public async Task<List<ComplianceReport>> GetExpiredAsync(
        DateTime threshold,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(r => r.GeneratedAt.HasValue && r.GeneratedAt.Value < threshold && r.IsReady)
            .ToListAsync(ct);

    /// <summary>
    /// Retrieves pending report generation requests queued for background document rendering.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of pending report entities ordered chronologically.</returns>
    public async Task<List<ComplianceReport>> GetPendingReportsAsync(
        CancellationToken ct = default
    ) =>
        await context
            .Set<ComplianceReport>()
            .Where(r => !r.IsReady && !r.IsDeleted)
            .OrderBy(r => r.CreatedAt)
            .Take(50)
            .ToListAsync(ct);
}
