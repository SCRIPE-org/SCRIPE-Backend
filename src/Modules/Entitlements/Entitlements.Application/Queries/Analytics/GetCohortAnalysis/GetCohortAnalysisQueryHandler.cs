using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetCohortAnalysis;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetCohortAnalysis;

/// <summary>
/// Handler for GetCohortAnalysisQuery — tenant retention cohort matrix.
/// Groups tenants by their signup month (first snapshot with ActiveSubscriptions > 0)
/// and tracks retention over subsequent months.
/// </summary>
public sealed class GetCohortAnalysisQueryHandler
    : IRequestHandler<GetCohortAnalysisQuery, Result<CohortAnalysisResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IPermissionChecker _permissionChecker;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public GetCohortAnalysisQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IPermissionChecker permissionChecker,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _snapshotRepo = snapshotRepo;
        _permissionChecker = permissionChecker;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<CohortAnalysisResponse>> Handle(
        GetCohortAnalysisQuery request,
        CancellationToken ct
    )
    {
        // This query has no tenant-scoping option at all — a cross-tenant retention matrix is
        // inherently platform-wide. Platform-admin only. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<CohortAnalysisResponse>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var now = DateTime.UtcNow;
        var cohortStart = request.CohortStart ?? now.AddMonths(-12);
        var cohortEnd = request.CohortEnd ?? now;

        var internalIds =
            _tenantInfoResolver != null
                ? await _tenantInfoResolver.GetInternalTenantIdsAsync(ct)
                : new HashSet<Guid>();
        var allSnapshots = (await _snapshotRepo.GetCohortDataAsync(cohortStart, cohortEnd, ct))
            .Where(s => !internalIds.Contains(s.TenantId))
            .ToList();

        // Group snapshots by tenant, find each tenant's first active month (cohort month)
        var tenantGroups = allSnapshots
            .GroupBy(s => s.TenantId)
            .Where(g => g.Any(s => s.ActiveSubscriptions > 0))
            .ToList();

        // Build cohort map: cohortMonth → list of tenant IDs
        var cohortMap = new Dictionary<DateTime, List<Guid>>();
        foreach (var group in tenantGroups)
        {
            var firstActive = group
                .OrderBy(s => s.Month)
                .FirstOrDefault(s => s.ActiveSubscriptions > 0);
            if (firstActive == null)
                continue;

            var cohortMonth = firstActive.Month;
            if (!cohortMap.ContainsKey(cohortMonth))
                cohortMap[cohortMonth] = new List<Guid>();
            cohortMap[cohortMonth].Add(group.Key);
        }

        // Build retention matrix
        var cohortRows = new List<CohortRow>();
        var maxMonths = 0;

        foreach (var (cohortMonth, tenantIds) in cohortMap.OrderBy(kv => kv.Key))
        {
            var initialCount = tenantIds.Count;
            var cells = new List<CohortCell>();

            var monthsFromCohort = (int)((cohortEnd - cohortMonth).TotalDays / 30);
            maxMonths = Math.Max(maxMonths, monthsFromCohort);

            for (var i = 0; i <= monthsFromCohort; i++)
            {
                var targetMonth = cohortMonth.AddMonths(i);
                var activeInMonth = allSnapshots.Count(s =>
                    tenantIds.Contains(s.TenantId)
                    && s.Month == targetMonth
                    && s.ActiveSubscriptions > 0
                );

                var retention =
                    initialCount > 0
                        ? Math.Round((decimal)activeInMonth / initialCount * 100, 1)
                        : 0m;

                cells.Add(new CohortCell(i, activeInMonth, retention));
            }

            cohortRows.Add(new CohortRow(cohortMonth, initialCount, cells));
        }

        return Result.Success<CohortAnalysisResponse>(
            new CohortAnalysisResponse { Cohorts = cohortRows, MaxMonthsTracked = maxMonths }
        );
    }
}
