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
/// Repository managing lifecycle, execution queueing, and SLA deadline queries for Data Subject Requests.
/// Supports cross-tenant administrative operations and background job processing.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the DataSubjectRequestRepository type.
/// </summary>
public class DataSubjectRequestRepository(ComplianceDbContext context)
    : Repository<DataSubjectRequest, Guid>(context),
        IDataSubjectRequestRepository
{
    /// <summary>
    /// Retrieves a batch of approved Data Subject Requests ready for automated module execution.
    /// Ignores ambient tenant query filters to process background execution queues across all tenants.
    /// </summary>
    /// <param name="batchSize">Maximum number of requests to retrieve.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Batch of approved requests with included status history.</returns>
    public async Task<List<DataSubjectRequest>> GetApprovedForExecutionAsync(
        int batchSize,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DataSubjectRequestRepository.GetApprovedForExecution"
        );
        return await context
            .Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Include(d => d.StatusHistory)
            .Where(d => d.Status == DsrStatus.Approved && !d.IsDeleted)
            .OrderBy(d => d.CreatedAt)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves pending or in-review requests approaching statutory SLA deadlines.
    /// Ignores ambient tenant query filters to monitor escalation risks across tenants.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of requests approaching deadline, ordered chronologically by deadline.</returns>
    public async Task<List<DataSubjectRequest>> GetApproachingDeadlineAsync(
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DataSubjectRequestRepository.GetApproachingDeadline"
        );
        return await AsNoTrackingIgnoreFilters()
            .Include(d => d.StatusHistory)
            .Where(d =>
                (d.Status == DsrStatus.Pending || d.Status == DsrStatus.InReview) && !d.IsDeleted
            )
            .Where(d => d.Deadline > DateTime.UtcNow)
            .OrderBy(d => d.Deadline)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves completed export requests whose generated files have exceeded retention thresholds.
    /// Ignores ambient tenant query filters to execute automated file cleanup jobs across all tenants.
    /// </summary>
    /// <param name="threshold">Cut-off timestamp before which exports are deemed expired.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of requests with expired export files.</returns>
    public async Task<List<DataSubjectRequest>> GetExpiredExportsAsync(
        DateTime threshold,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DataSubjectRequestRepository.GetExpiredExports"
        );
        return await context
            .Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Where(d =>
                (d.ExportFileUrl != null || d.ExportDataJson != null)
                && (
                    (d.ExportGeneratedAt.HasValue && d.ExportGeneratedAt.Value < threshold)
                    || (d.CompletedAt.HasValue && d.CompletedAt.Value < threshold)
                )
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<DsrDashboardSummary> GetDashboardSummaryAsync(
        Guid? tenantId,
        DateTime utcNow,
        int recentTake = 10,
        CancellationToken ct = default
    )
    {
        var boundedTake = Math.Clamp(recentTake, 1, 100);
        var baseQuery = AsNoTracking()
            .Where(d => !d.IsDeleted && (!tenantId.HasValue || d.TenantId == tenantId));

        var openQuery = baseQuery.Where(d =>
            d.Status != DsrStatus.Completed
            && d.Status != DsrStatus.Cancelled
            && d.Status != DsrStatus.Rejected
        );

        var openCount = await openQuery.CountAsync(ct);
        var pendingCount = await openQuery.CountAsync(d => d.Status == DsrStatus.Pending, ct);
        var overdueCount = await openQuery.CountAsync(d => d.Deadline < utcNow, ct);

        var completedQuery = baseQuery.Where(d => d.Status == DsrStatus.Completed);
        var totalCompletedCount = await completedQuery.CountAsync(ct);
        var completedOnTimeCount = await completedQuery.CountAsync(
            d => d.CompletedAt.HasValue && d.CompletedAt.Value <= d.Deadline,
            ct
        );

        var recentDsrs = await openQuery
            .OrderByDescending(d => d.CreatedAt)
            .Take(boundedTake)
            .Select(d => new DsrDashboardRecentItem(
                d.Id,
                d.TenantId,
                d.SubjectEmail,
                d.SubjectType,
                d.RequestType,
                d.Status,
                d.RegulationProfile != null ? d.RegulationProfile.Code : string.Empty,
                d.Deadline,
                d.CreatedAt,
                d.CompletedAt
            ))
            .ToListAsync(ct);

        return new DsrDashboardSummary(
            OpenCount: openCount,
            PendingCount: pendingCount,
            OverdueCount: overdueCount,
            TotalCompletedCount: totalCompletedCount,
            CompletedOnTimeCount: completedOnTimeCount,
            RecentDsrs: recentDsrs
        );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DsrDashboardRecentItem>> GetReportRowsAsync(
        Guid? tenantId,
        DateTime? periodStart,
        DateTime? periodEnd,
        Guid? regulationProfileId,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var boundedTake = Math.Clamp(maxRows, 1, 50_000);
        var query = AsNoTracking()
            .Where(d => !d.IsDeleted && (!tenantId.HasValue || d.TenantId == tenantId));

        if (periodStart.HasValue)
            query = query.Where(d => d.CreatedAt >= periodStart.Value);

        if (periodEnd.HasValue)
            query = query.Where(d => d.CreatedAt <= periodEnd.Value);

        if (regulationProfileId.HasValue)
            query = query.Where(d => d.RegulationProfileId == regulationProfileId.Value);

        return await query
            .OrderByDescending(d => d.CreatedAt)
            .Take(boundedTake)
            .Select(d => new DsrDashboardRecentItem(
                d.Id,
                d.TenantId,
                d.SubjectEmail,
                d.SubjectType,
                d.RequestType,
                d.Status,
                d.RegulationProfile != null ? d.RegulationProfile.Code : string.Empty,
                d.Deadline,
                d.CreatedAt,
                d.CompletedAt
            ))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a Data Subject Request by ID with full status transition history (read-only).
    /// Respects ambient tenant isolation boundaries for HTTP request processing.
    /// </summary>
    /// <param name="id">The unique identifier of the request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching request with history, or null if not found.</returns>
    public async Task<DataSubjectRequest?> GetWithHistoryAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Include(d => d.StatusHistory.OrderByDescending(h => h.OccurredAt))
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);

    /// <summary>
    /// Retrieves a tracked Data Subject Request with full status history for mutation and transition updates.
    /// Intentionally does NOT activate <see cref="RlsElevationScope"/> itself: verified platform HTTP
    /// handlers and background jobs (for example, <c>DsrEscalationJob</c>) must wrap calls in
    /// <see cref="RlsElevationReason.ComplianceDsr"/>, while tenant-scoped HTTP callers remain unelevated
    /// so database-level FORCE ROW LEVEL SECURITY stays fail-closed alongside application scope checks.
    /// </summary>
    /// <param name="id">The unique identifier of the request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The tracked request entity, or null if not found.</returns>
    public async Task<DataSubjectRequest?> GetWithHistoryForUpdateAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        await context
            .Set<DataSubjectRequest>()
            .IgnoreQueryFilters()
            .Include(d => d.StatusHistory.OrderByDescending(h => h.OccurredAt))
            .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);
}

/// <summary>
/// Repository managing individual module processing tracking records for distributed DSR execution.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the DsrModuleExecutionRepository type.
/// </summary>
public class DsrModuleExecutionRepository(ComplianceDbContext context)
    : Repository<DsrModuleExecution, Guid>(context),
        IDsrModuleExecutionRepository
{
    /// <summary>
    /// Retrieves all module execution records associated with a specific Data Subject Request.
    /// </summary>
    /// <param name="dsrId">The unique identifier of the parent Data Subject Request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of module execution records.</returns>
    public async Task<List<DsrModuleExecution>> GetByDsrAsync(
        Guid dsrId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DsrModuleExecutionRepository.GetByDsr"
        );
        return await context
            .Set<DsrModuleExecution>()
            .IgnoreQueryFilters()
            .Where(e => e.DataSubjectRequestId == dsrId && !e.IsDeleted)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves failed module execution attempts eligible for automated retry.
    /// </summary>
    /// <param name="dsrId">The unique identifier of the parent Data Subject Request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of failed executions with retry counts below maximum threshold.</returns>
    public async Task<List<DsrModuleExecution>> GetFailedForRetryAsync(
        Guid dsrId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.ComplianceDsr,
            "DsrModuleExecutionRepository.GetFailedForRetry"
        );
        return await context
            .Set<DsrModuleExecution>()
            .IgnoreQueryFilters()
            .Where(e =>
                e.DataSubjectRequestId == dsrId
                && !e.IsDeleted
                && !e.IsCompleted
                && e.RetryCount < 3
            )
            .ToListAsync(ct);
    }
}
