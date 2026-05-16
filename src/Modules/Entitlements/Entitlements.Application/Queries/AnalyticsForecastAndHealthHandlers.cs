using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for GetRevenueForecastQuery — linear regression on MRR trend.
/// Regression is computed in C# (not SQL) for multi-DB compatibility.
/// Clearly labeled as "Projected" — not a statistical forecast.
/// </summary>
public sealed class GetRevenueForecastQueryHandler
    : IRequestHandler<GetRevenueForecastQuery, Result<RevenueForecastResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;

    public GetRevenueForecastQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ISubscriptionRepository subscriptionRepo)
    {
        _snapshotRepo = snapshotRepo;
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result<RevenueForecastResponse>> Handle(
        GetRevenueForecastQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var tenantId = request.TenantId ?? Guid.Empty;
        var forecastMonths = Math.Clamp(request.ForecastMonths, 3, 12);

        // Get 12 months of historical data
        var from = now.AddMonths(-12);
        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, now, ct);

        if (snapshots.Count < 3)
        {
            return Result.Success<RevenueForecastResponse>(new RevenueForecastResponse
            {
                Historical = Array.Empty<ForecastPoint>(),
                Projected = Array.Empty<ForecastPoint>(),
                ConfidenceLevel = 0m,
                Currency = "USD",
            });
        }

        // Build historical points
        var historical = snapshots.Select(s => new ForecastPoint(
            s.Month, s.MrrEnd, null, null
        )).ToList();

        // ── Linear Regression (C# — provider-agnostic) ──
        var n = snapshots.Count;
        var xValues = Enumerable.Range(0, n).Select(i => (double)i).ToArray();
        var yValues = snapshots.Select(s => (double)s.MrrEnd).ToArray();

        var sumX = xValues.Sum();
        var sumY = yValues.Sum();
        var sumXY = xValues.Zip(yValues, (x, y) => x * y).Sum();
        var sumX2 = xValues.Sum(x => x * x);

        var slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);
        var intercept = (sumY - slope * sumX) / n;

        // Standard error for confidence band
        var residuals = xValues.Zip(yValues, (x, y) => y - (slope * x + intercept));
        var sse = residuals.Sum(r => r * r);
        var standardError = Math.Sqrt(sse / Math.Max(1, n - 2));
        var confidenceMultiplier = 1.96; // 95% confidence

        // Build projected points
        var projected = new List<ForecastPoint>();
        for (var i = 1; i <= forecastMonths; i++)
        {
            var x = n - 1 + i;
            var predictedMrr = (decimal)(slope * x + intercept);
            predictedMrr = Math.Max(0, predictedMrr); // MRR cannot be negative

            var band = (decimal)(confidenceMultiplier * standardError * Math.Sqrt(1.0 + 1.0 / n + Math.Pow(x - sumX / n, 2) / (sumX2 - sumX * sumX / n)));
            var upper = predictedMrr + band;
            var lower = Math.Max(0, predictedMrr - band);

            var month = snapshots[^1].Month.AddMonths(i);
            projected.Add(new ForecastPoint(month, Math.Round(predictedMrr, 2), Math.Round(upper, 2), Math.Round(lower, 2)));
        }

        // R² confidence level
        var meanY = yValues.Average();
        var sst = yValues.Sum(y => Math.Pow(y - meanY, 2));
        var rSquared = sst > 0 ? Math.Round((decimal)(1 - sse / sst) * 100, 1) : 0m;

        return Result.Success<RevenueForecastResponse>(new RevenueForecastResponse
        {
            Historical = historical,
            Projected = projected,
            ProjectedMrr3Months = forecastMonths >= 3 ? projected[Math.Min(2, projected.Count - 1)].Mrr : 0m,
            ProjectedMrr6Months = forecastMonths >= 6 ? projected[Math.Min(5, projected.Count - 1)].Mrr : 0m,
            ProjectedMrr12Months = forecastMonths >= 12 ? projected[Math.Min(11, projected.Count - 1)].Mrr : 0m,
            ConfidenceLevel = rSquared,
            Currency = "USD",
        });
    }
}

/// <summary>
/// Handler for GetTenantHealthScoresQuery — paginated tenant health scores.
/// </summary>
public sealed class GetTenantHealthScoresQueryHandler
    : IRequestHandler<GetTenantHealthScoresQuery, Result<TenantHealthScoresPagedResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ITenantInfoResolver _tenantInfo;

    public GetTenantHealthScoresQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ITenantInfoResolver tenantInfo)
    {
        _snapshotRepo = snapshotRepo;
        _tenantInfo = tenantInfo;
    }

    public async Task<Result<TenantHealthScoresPagedResponse>> Handle(
        GetTenantHealthScoresQuery request, CancellationToken ct)
    {
        var pageSize = Math.Min(request.PageSize, 100);

        var (items, totalCount) = await _snapshotRepo.GetLatestSnapshotsPagedAsync(
            request.Page, pageSize, request.SortBy, request.SortDesc,
            request.MinHealthScore, request.MaxHealthScore, ct);

        if (items.Count == 0)
        {
            return Result.Success<TenantHealthScoresPagedResponse>(new TenantHealthScoresPagedResponse
            {
                Items = Array.Empty<TenantHealthScoreResponse>(),
                TotalCount = 0,
                Page = request.Page,
                PageSize = pageSize,
            });
        }

        // Batch resolve tenant names
        var tenantIds = items.Select(s => s.TenantId).Distinct();
        var tenantInfoMap = await _tenantInfo.GetByIdsAsync(tenantIds, ct);

        var responses = items.Select(s =>
        {
            var info = tenantInfoMap.GetValueOrDefault(s.TenantId);
            var scoreChange = s.HealthScore - s.PreviousHealthScore;
            return new TenantHealthScoreResponse
            {
                TenantId = s.TenantId,
                TenantName = info?.Name ?? "Unknown",
                TenantCode = info?.Code ?? "",
                HealthScore = s.HealthScore,
                PreviousHealthScore = s.PreviousHealthScore,
                ScoreChange = scoreChange,
                RiskLevel = s.HealthScore >= 80 ? "Healthy" : s.HealthScore >= 40 ? "Moderate" : "AtRisk",
                CurrentMrr = s.MrrEnd,
                ActiveSubscriptions = s.ActiveSubscriptions,
                AdminLoginCount = s.AdminLoginCount,
                ActiveUserCount = s.ActiveUserCount,
                TotalUserCount = s.TotalUserCount,
                Currency = s.Currency,
            };
        }).ToList();

        // Count by risk level from the full dataset (not just current page)
        var allLatest = await _snapshotRepo.GetLatestSnapshotsPagedAsync(1, int.MaxValue, null, false, null, null, ct);
        var atRisk = allLatest.Items.Count(s => s.HealthScore < 40);
        var moderate = allLatest.Items.Count(s => s.HealthScore >= 40 && s.HealthScore < 80);
        var healthy = allLatest.Items.Count(s => s.HealthScore >= 80);

        return Result.Success<TenantHealthScoresPagedResponse>(new TenantHealthScoresPagedResponse
        {
            Items = responses,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = pageSize,
            AtRiskCount = atRisk,
            ModerateCount = moderate,
            HealthyCount = healthy,
        });
    }
}

/// <summary>
/// Handler for GetTenantHealthByIdQuery — detailed health breakdown for a single tenant.
/// </summary>
public sealed class GetTenantHealthByIdQueryHandler
    : IRequestHandler<GetTenantHealthByIdQuery, Result<TenantHealthScoreResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ITenantInfoResolver _tenantInfo;

    public GetTenantHealthByIdQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ITenantInfoResolver tenantInfo)
    {
        _snapshotRepo = snapshotRepo;
        _tenantInfo = tenantInfo;
    }

    public async Task<Result<TenantHealthScoreResponse>> Handle(
        GetTenantHealthByIdQuery request, CancellationToken ct)
    {
        var snapshot = await _snapshotRepo.GetLatestForTenantAsync(request.TenantId, ct);
        if (snapshot == null)
            return Result.Failure<TenantHealthScoreResponse>(Error.NotFound("No analytics data found for this tenant."));

        var info = await _tenantInfo.GetByIdAsync(request.TenantId, ct);
        var scoreChange = snapshot.HealthScore - snapshot.PreviousHealthScore;

        return Result.Success<TenantHealthScoreResponse>(new TenantHealthScoreResponse
        {
            TenantId = snapshot.TenantId,
            TenantName = info?.Name ?? "Unknown",
            TenantCode = info?.Code ?? "",
            HealthScore = snapshot.HealthScore,
            PreviousHealthScore = snapshot.PreviousHealthScore,
            ScoreChange = scoreChange,
            RiskLevel = snapshot.HealthScore >= 80 ? "Healthy" : snapshot.HealthScore >= 40 ? "Moderate" : "AtRisk",
            CurrentMrr = snapshot.MrrEnd,
            ActiveSubscriptions = snapshot.ActiveSubscriptions,
            AdminLoginCount = snapshot.AdminLoginCount,
            ActiveUserCount = snapshot.ActiveUserCount,
            TotalUserCount = snapshot.TotalUserCount,
            Currency = snapshot.Currency,
        });
    }
}
