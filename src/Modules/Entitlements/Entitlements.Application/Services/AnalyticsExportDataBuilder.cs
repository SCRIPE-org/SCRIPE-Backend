using Core.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Shared revenue analytics snapshot loader, KPI aggregator, and FLS-redaction builder
/// for <see cref="IDocumentGenerationService"/> exports, scheduled reports, and the
/// <c>entitlements.analytics</c> report dataset provider.
/// </summary>
public static class AnalyticsExportDataBuilder
{
    /// <summary>
    /// Queries snapshots in <c>AsNoTracking()</c> mode for the specified tenant or platform aggregates,
    /// computes KPIs, optionally populates MRR movements and tenant health rows, and applies FLS scrubbing.
    /// </summary>
    public static async Task<AnalyticsExportData> BuildAsync(
        IAnalyticsSnapshotRepository snapshotRepo,
        ICurrentUser currentUser,
        IIdEncryptionService? idEncryption,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        Guid? tenantId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? currencyOverride = null,
        bool includeMrrMovement = true,
        bool includeHealth = false,
        string? generatedByOverride = null,
        CancellationToken ct = default
    )
    {
        var to = toUtc ?? DateTime.UtcNow;
        var from = fromUtc ?? to.AddMonths(-12);

        var snapshots = tenantId.HasValue
            ? await snapshotRepo.GetByTenantAsync(tenantId.Value, from, to, ct)
            : await snapshotRepo.GetPlatformAggregatesAsync(from, to, ct);

        var latest = snapshots.OrderByDescending(s => s.Month).FirstOrDefault();

        IReadOnlyList<MrrMovementPoint> movements = includeMrrMovement
            ? snapshots
                .OrderBy(s => s.Month)
                .Select(s => new MrrMovementPoint(
                    s.Month,
                    s.MrrStart,
                    s.MrrEnd,
                    s.MrrNew,
                    s.MrrExpansion,
                    s.MrrContraction,
                    s.MrrChurn,
                    s.MrrReactivation,
                    s.MrrEnd - s.MrrStart
                ))
                .ToList()
            : Array.Empty<MrrMovementPoint>();

        IReadOnlyList<TenantHealthScoreResponse> healthScores =
            Array.Empty<TenantHealthScoreResponse>();
        if (includeHealth)
        {
            var healthSnapshots = tenantId.HasValue
                ? await snapshotRepo.GetByTenantAsync(tenantId.Value, to.AddMonths(-1), to, ct)
                : await snapshotRepo.GetPlatformAggregatesAsync(to.AddMonths(-1), to, ct);

            healthScores = healthSnapshots
                .Where(s => s.TenantId != Guid.Empty)
                .Select(s => new TenantHealthScoreResponse
                {
                    TenantId = idEncryption?.Encrypt(s.TenantId) ?? string.Empty,
                    TenantName = $"Tenant-{s.TenantId.ToString()[..8]}",
                    HealthScore = s.HealthScore,
                    PreviousHealthScore = s.PreviousHealthScore,
                    CurrentMrr = s.MrrEnd,
                    ActiveSubscriptions = s.ActiveSubscriptions,
                    ActiveUserCount = s.ActiveUserCount,
                    TotalUserCount = s.TotalUserCount,
                    AdminLoginCount = s.AdminLoginCount,
                    Currency = s.Currency,
                })
                .ToList();
        }

        var exportData = new AnalyticsExportData
        {
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = generatedByOverride ?? currentUser.Username ?? "System",
            Currency = string.IsNullOrWhiteSpace(currencyOverride)
                ? (latest?.Currency ?? "USD")
                : currencyOverride.Trim().ToUpperInvariant(),
            PeriodFrom = from,
            PeriodTo = to,
            CurrentMrr = latest?.MrrEnd ?? 0m,
            CurrentArr = (latest?.MrrEnd ?? 0m) * 12m,
            Arpu = latest?.Arpu ?? 0m,
            ActiveSubscriptions = latest?.ActiveSubscriptions ?? 0,
            TrialSubscriptions = latest?.TrialSubscriptions ?? 0,
            TrialConversionRate =
                latest != null && latest.TrialSubscriptions > 0
                    ? Math.Round(
                        (decimal)latest.TrialConversions / latest.TrialSubscriptions * 100m,
                        1
                    )
                    : 0m,
            ChurnRate =
                latest != null && latest.ActiveSubscriptions > 0
                    ? Math.Round(
                        (decimal)latest.ChurnedSubscriptions / latest.ActiveSubscriptions * 100m,
                        1
                    )
                    : 0m,
            NetRevenueRetention =
                latest != null && latest.MrrStart > 0m
                    ? Math.Round((latest.MrrEnd - latest.MrrNew) / latest.MrrStart * 100m, 1)
                    : 100m,
            MrrMovements = movements,
            HealthScores = healthScores,
        };

        var restrictedFields = await AnalyticsExportRedactionHelper.ResolveRestrictedFieldsAsync(
            restrictedFieldsResolver,
            currentUser,
            ct
        );
        return AnalyticsExportRedactionHelper.Scrub(exportData, restrictedFields);
    }
}
