using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetRevenueForecast;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetRevenueForecast;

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
    private readonly IPermissionChecker _permissionChecker;

    public GetRevenueForecastQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ISubscriptionRepository subscriptionRepo,
        IPermissionChecker permissionChecker
    )
    {
        _snapshotRepo = snapshotRepo;
        _subscriptionRepo = subscriptionRepo;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<RevenueForecastResponse>> Handle(
        GetRevenueForecastQuery request,
        CancellationToken ct
    )
    {
        // Ownership gate — see SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (request.TenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(request.TenantId.Value, ct))
                return Result.Failure<RevenueForecastResponse>(Error.NotFound("Tenant not found."));
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<RevenueForecastResponse>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var now = DateTime.UtcNow;
        var tenantId = request.TenantId ?? Guid.Empty;
        var forecastMonths = Math.Clamp(request.ForecastMonths, 3, 12);

        // Get 12 months of historical data
        var from = now.AddMonths(-12);
        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, now, ct);

        if (snapshots.Count < 3)
        {
            return Result.Success<RevenueForecastResponse>(
                new RevenueForecastResponse
                {
                    Historical = Array.Empty<ForecastPoint>(),
                    Projected = Array.Empty<ForecastPoint>(),
                    ConfidenceLevel = 0m,
                    Currency = "USD",
                }
            );
        }

        // Build historical points
        var historical = snapshots
            .Select(s => new ForecastPoint(s.Month, s.MrrEnd, null, null))
            .ToList();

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

            var band = (decimal)(
                confidenceMultiplier
                * standardError
                * Math.Sqrt(1.0 + 1.0 / n + Math.Pow(x - sumX / n, 2) / (sumX2 - sumX * sumX / n))
            );
            var upper = predictedMrr + band;
            var lower = Math.Max(0, predictedMrr - band);

            var month = snapshots[^1].Month.AddMonths(i);
            projected.Add(
                new ForecastPoint(
                    month,
                    Math.Round(predictedMrr, 2),
                    Math.Round(upper, 2),
                    Math.Round(lower, 2)
                )
            );
        }

        // R² confidence level
        var meanY = yValues.Average();
        var sst = yValues.Sum(y => Math.Pow(y - meanY, 2));
        var rSquared = sst > 0 ? Math.Round((decimal)(1 - sse / sst) * 100, 1) : 0m;

        return Result.Success<RevenueForecastResponse>(
            new RevenueForecastResponse
            {
                Historical = historical,
                Projected = projected,
                ProjectedMrr3Months =
                    forecastMonths >= 3 ? projected[Math.Min(2, projected.Count - 1)].Mrr : 0m,
                ProjectedMrr6Months =
                    forecastMonths >= 6 ? projected[Math.Min(5, projected.Count - 1)].Mrr : 0m,
                ProjectedMrr12Months =
                    forecastMonths >= 12 ? projected[Math.Min(11, projected.Count - 1)].Mrr : 0m,
                ConfidenceLevel = rSquared,
                Currency = "USD",
            }
        );
    }
}
