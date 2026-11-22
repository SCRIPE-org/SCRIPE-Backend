using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Handler for GetHubActivitySummaryQuery.
///
/// Returns a lightweight activity summary for the Hub page side panel:
///  - Today's action count + distinct modules
///  - Yesterday's count (for trend % calculation)
///  - Last 4 recent entity changes (Create/Update/Delete)
///
/// Uses the existing IAuditLogRepository + IDataScopeService — no new tables.
/// </summary>
public sealed class GetHubActivitySummaryQueryHandler
    : IRequestHandler<GetHubActivitySummaryQuery, Result<HubActivitySummaryResponse>>
{
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetHubActivitySummaryQueryHandler"/>.
    /// </summary>
    /// <param name="auditLogRepository">Repository for querying audit log entries.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    public GetHubActivitySummaryQueryHandler(
        IAuditLogRepository auditLogRepository,
        IDataScopeService dataScopeService
    )
    {
        _auditLogRepository = auditLogRepository;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Handles <see cref="GetHubActivitySummaryQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<HubActivitySummaryResponse>> Handle(
        GetHubActivitySummaryQuery request,
        CancellationToken ct
    )
    {
        // Scope to current admin's accessible tenants (same as audit.view)
        var tenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("audit.view", ct);

        var todayUtc = DateTime.UtcNow.Date;
        var yesterdayUtc = todayUtc.AddDays(-1);

        // ── Today's stats ──────────────────────────────────────────────
        var todayFilter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            DateFrom = todayUtc,
            DateTo = todayUtc.AddDays(1),
        };

        var todayResult = await _auditLogRepository.GetPagedAsync(todayFilter, 1, 1, ct);
        var todayActionCount = todayResult.TotalCount;

        // Get distinct module count via analytics summary
        var todaySummary = await _auditLogRepository.GetAnalyticsSummaryAsync(
            tenantIds,
            todayUtc,
            todayUtc.AddDays(1),
            ct
        );
        var todayModuleCount = todaySummary.ModuleBreakdown.Count;

        // ── Yesterday's stats (for trend) ──────────────────────────────
        var yesterdayFilter = new AuditLogFilter
        {
            TenantIds = tenantIds,
            DateFrom = yesterdayUtc,
            DateTo = todayUtc,
        };

        var yesterdayResult = await _auditLogRepository.GetPagedAsync(yesterdayFilter, 1, 1, ct);
        var yesterdayActionCount = yesterdayResult.TotalCount;

        // ── Recent entity changes (last 4) ─────────────────────────────
        var recentChanges = await _auditLogRepository.GetRecentChangesAsync(tenantIds, 4, ct);

        var recentItems = recentChanges
            .Select(a => new HubRecentItemResponse(
                a.EventType,
                a.EntityType,
                a.ModuleTag,
                a.Username,
                a.Timestamp
            ))
            .ToList();

        return Result<HubActivitySummaryResponse>.Success(
            new HubActivitySummaryResponse(
                todayActionCount,
                todayModuleCount,
                yesterdayActionCount,
                recentItems
            )
        );
    }
}
