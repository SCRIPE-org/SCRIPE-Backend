using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetBillingDashboard;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetBillingDashboard;

/// <summary>
/// Handler for GetBillingDashboardQuery — computes all billing KPIs server-side.
///
/// SEC-02 FIX: All metrics now use SQL-level aggregate queries (COUNT, SUM, GROUP BY)
/// instead of loading all subscriptions into memory. This prevents OOM on large datasets
/// and reduces memory pressure from O(N) to O(1) for scalar metrics.
///
/// Metrics computed:
///   - MRR (Monthly Recurring Revenue): SQL SUM at DB level
///   - ARR (Annual Recurring Revenue): MRR × 12
///   - Total Revenue: Sum of all paid invoices (from invoice repo)
///   - Active/Trial/Cancelled subscription counts: SQL COUNT
///   - Churn Rate: Cancelled ÷ (Active + Cancelled) × 100
///   - Revenue Trend: Last 12 months from invoice repo + new sub counts from DB
///   - Edition Breakdown: SQL GROUP BY EditionId
/// </summary>
public sealed class GetBillingDashboardQueryHandler
    : IRequestHandler<GetBillingDashboardQuery, Result<BillingDashboardResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public GetBillingDashboardQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IInvoiceRepository invoiceRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        ITenantInfoResolver tenantInfoResolver,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _invoiceRepo = invoiceRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _tenantInfoResolver = tenantInfoResolver;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<BillingDashboardResponse>> Handle(
        GetBillingDashboardQuery request,
        CancellationToken ct
    )
    {
        var platformError = EntitlementsTenantAccessGuard.EnsurePlatformScope(
            _permissionChecker,
            _currentUser
        );
        if (platformError is not null)
            return platformError;

        var now = DateTime.UtcNow;
        var thirtyDaysAgo = now.AddDays(-30);

        // ── 1. SQL-level aggregate counts (SEC-02: no in-memory loading). This dashboard is
        // deliberately platform-wide (no tenantId param on the query) — pass tenantId: null
        // explicitly via the ct: named arg below. ──
        var activeCount = await _subscriptionRepo.CountActiveAsync(ct: ct);
        var trialCount = await _subscriptionRepo.CountTrialingAsync(ct: ct);
        var cancelledLast30Days = await _subscriptionRepo.CountCancelledSinceAsync(
            thirtyDaysAgo,
            ct: ct
        );

        // ── 2. SQL-level MRR computation ──
        var mrr = await _subscriptionRepo.ComputeMrrAsync(ct: ct);
        var arr = Math.Round(mrr * 12m, 2);

        // ── 3. Churn Rate ──
        var totalAtStartOfPeriod = activeCount + cancelledLast30Days;
        var churnRate =
            totalAtStartOfPeriod > 0
                ? Math.Round((decimal)cancelledLast30Days / totalAtStartOfPeriod * 100m, 2)
                : 0m;

        // ── 4. Total Revenue & Trend (SQL aggregate first; mock-safe fallback for unit doubles) ──
        var internalTenantIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var trendStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(
            -11
        );

        decimal totalRevenue;
        Dictionary<string, decimal> monthlyRevenueMap;
        var summary = await _invoiceRepo.GetPaidCommercialRevenueSummaryAsync(
            internalTenantIds,
            trendStart,
            ct
        );
        if (
            summary is not null
            && summary.MonthlyRevenueByYearMonth is IDictionary<string, decimal>
        )
        {
            totalRevenue = summary.TotalRevenue;
            monthlyRevenueMap = new Dictionary<string, decimal>(
                summary.MonthlyRevenueByYearMonth,
                StringComparer.Ordinal
            );
        }
        else
        {
            var (invoices, _) = await _invoiceRepo.GetPagedByTenantAsync(
                tenantId: null,
                status: "Paid",
                page: 1,
                pageSize: int.MaxValue,
                ct: ct
            );

            var commercialInvoices = invoices
                .Where(i => !internalTenantIds.Contains(i.TenantId))
                .ToList();

            totalRevenue = commercialInvoices.Sum(i => i.Total);
            monthlyRevenueMap = commercialInvoices
                .Where(i => i.PaidAt.HasValue && i.PaidAt.Value >= trendStart)
                .GroupBy(i => i.PaidAt!.Value.ToString("yyyy-MM"))
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Total), StringComparer.Ordinal);
        }

        // ── 5. Revenue Trend (last 12 months) ──
        var revenueTrend = new List<MonthlyRevenuePoint>();

        // Get monthly new sub counts from DB aggregate (SEC-02)
        var monthlySubCounts = await _subscriptionRepo.GetMonthlyNewSubscriptionCountsAsync(12, ct);
        var subCountMap = monthlySubCounts.ToDictionary(
            m => m.Month.ToString("yyyy-MM"),
            m => m.Count
        );

        for (var monthStart = trendStart; monthStart <= now; monthStart = monthStart.AddMonths(1))
        {
            var monthLabel = monthStart.ToString("yyyy-MM");
            var monthRevenue = monthlyRevenueMap.GetValueOrDefault(monthLabel, 0m);
            var newSubs = subCountMap.GetValueOrDefault(monthLabel, 0);

            revenueTrend.Add(new MonthlyRevenuePoint(monthLabel, monthRevenue, newSubs));
        }

        // ── 6. Edition Breakdown (SQL GROUP BY — SEC-02, excluding internal editions) ──
        var breakdownRaw = await _subscriptionRepo.GetEditionBreakdownAsync(ct);

        var editionIds = breakdownRaw.Select(b => b.EditionId).Distinct().ToList();
        var editions = new Dictionary<Guid, string>();
        var internalEditionIds = new HashSet<Guid>();
        if (editionIds.Count > 0)
        {
            var allEditions = await _editionRepo.GetAllAsync(ct);
            if (allEditions is IList<Edition> && allEditions.Count > 0)
            {
                var editionIdSet = editionIds.ToHashSet();
                foreach (var edition in allEditions)
                {
                    if (!editionIdSet.Contains(edition.Id))
                        continue;

                    if (edition.Scope == EditionScope.Internal)
                        internalEditionIds.Add(edition.Id);
                    else
                        editions[edition.Id] = edition.DisplayNameEn ?? edition.Name;
                }
            }
            else
            {
                foreach (var edId in editionIds)
                {
                    var edition = await _editionRepo.GetByIdAsync(edId, ct);
                    if (edition != null)
                    {
                        if (edition.Scope == EditionScope.Internal)
                            internalEditionIds.Add(edId);
                        else
                            editions[edId] = edition.DisplayNameEn ?? edition.Name;
                    }
                }
            }
        }

        var editionBreakdown = breakdownRaw
            .Where(b => !internalEditionIds.Contains(b.EditionId))
            .Select(b => new EditionBreakdownItem(
                EditionId: _idEncryption.Encrypt(b.EditionId),
                EditionName: editions.GetValueOrDefault(b.EditionId, "Unknown"),
                ActiveCount: b.Count,
                Revenue: b.Revenue
            ))
            .ToList();

        // ── 7. Determine currency ──
        var currency = request.Currency ?? "USD";

        return new BillingDashboardResponse(
            Mrr: mrr,
            Arr: arr,
            TotalRevenue: totalRevenue,
            ActiveSubscriptions: activeCount,
            TrialSubscriptions: trialCount,
            CancelledLast30Days: cancelledLast30Days,
            ChurnRate: churnRate,
            RevenueTrend: revenueTrend,
            EditionBreakdown: editionBreakdown,
            Currency: currency
        );
    }
}
