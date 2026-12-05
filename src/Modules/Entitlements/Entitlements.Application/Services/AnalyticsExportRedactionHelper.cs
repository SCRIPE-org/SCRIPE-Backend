using Core.Application.Abstractions;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Services;

/// <summary>
/// Shared field-level security (FLS) redaction helpers for revenue analytics binary exports
/// across CSV, Excel, and PDF output formats.
/// </summary>
public static class AnalyticsExportRedactionHelper
{
    private const string RedactedPlaceholder = "[REDACTED]";
    private static readonly string[] ResourceNames = ["revenue_analytics", "analytics"];

    /// <summary>
    /// Resolves and unions restricted field keys across revenue analytics FLS resources.
    /// Returns an empty set when no resolver is supplied or the caller is the protected system admin.
    /// </summary>
    public static async Task<IReadOnlySet<string>> ResolveRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        ICurrentUser? currentUser,
        CancellationToken ct = default
    )
    {
        if (resolver is null || currentUser?.IsSystemProtectedAdmin == true)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var combined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in ResourceNames)
        {
            var fields = await resolver.GetRestrictedFieldsAsync(resource, ct);
            foreach (var field in fields)
            {
                combined.Add(field);
            }
        }

        return combined;
    }

    /// <summary>
    /// Scrubs restricted KPI, MRR movement, cohort, tenant health, and forecast fields from
    /// <see cref="AnalyticsExportData"/> prior to CSV, Excel, or PDF serialization.
    /// </summary>
    public static AnalyticsExportData Scrub(
        AnalyticsExportData data,
        IReadOnlySet<string> restricted
    )
    {
        if (restricted.Count == 0)
        {
            return data;
        }

        var hideGeneratedBy = IsAny(restricted, "generatedBy", "username", "userName");
        var hideCurrency = IsAny(restricted, "currency");
        var hidePeriodFrom = IsAny(restricted, "periodFrom", "from");
        var hidePeriodTo = IsAny(restricted, "periodTo", "to");

        var hideCurrentMrr = IsAny(restricted, "currentMrr", "mrr");
        var hideCurrentArr = IsAny(restricted, "currentArr", "arr", "currentMrr", "mrr");
        var hideArpu = IsAny(restricted, "arpu");
        var hideActiveSubs = IsAny(restricted, "activeSubscriptions");
        var hideTrialSubs = IsAny(restricted, "trialSubscriptions");
        var hideTrialConv = IsAny(restricted, "trialConversionRate");
        var hideChurnRate = IsAny(restricted, "churnRate");
        var hideNrr = IsAny(restricted, "netRevenueRetention", "nrr");

        var hideMrrMovements = IsAny(restricted, "mrrMovements", "movements");
        var hideMrrStart = IsAny(restricted, "mrrStart", "currentMrr", "mrr");
        var hideMrrEnd = IsAny(restricted, "mrrEnd", "currentMrr", "mrr");
        var hideMrrNew = IsAny(restricted, "new", "mrrNew");
        var hideMrrExpansion = IsAny(restricted, "expansion", "mrrExpansion");
        var hideMrrContraction = IsAny(restricted, "contraction", "mrrContraction");
        var hideMrrChurn = IsAny(restricted, "churn", "mrrChurn");
        var hideMrrReactivation = IsAny(restricted, "reactivation", "mrrReactivation");
        var hideNetChange = IsAny(restricted, "netChange") || hideMrrStart || hideMrrEnd;

        var hideCohorts = IsAny(restricted, "cohortRows", "cohorts", "retention");

        var hideHealthSection = IsAny(restricted, "healthScores");
        var hideTenantId = IsAny(restricted, "tenantId");
        var hideTenantName = IsAny(restricted, "tenantName");
        var hideTenantCode = IsAny(restricted, "tenantCode");
        var hideHealthScore = IsAny(restricted, "healthScore");
        var hideRiskLevel = IsAny(restricted, "riskLevel") || hideHealthScore;
        var hideActiveUsers = IsAny(restricted, "activeUserCount");
        var hideTotalUsers = IsAny(restricted, "totalUserCount");
        var hideAdminLogins = IsAny(restricted, "adminLoginCount");

        var hideForecast = IsAny(restricted, "forecastPoints", "forecast", "projected");
        var hideProj3 =
            hideForecast || IsAny(restricted, "projectedMrr3Months", "currentMrr", "mrr");
        var hideProj6 =
            hideForecast || IsAny(restricted, "projectedMrr6Months", "currentMrr", "mrr");
        var hideProj12 =
            hideForecast || IsAny(restricted, "projectedMrr12Months", "currentMrr", "mrr");

        IReadOnlyList<MrrMovementPoint> movements = hideMrrMovements
            ? Array.Empty<MrrMovementPoint>()
            : data
                .MrrMovements.Select(m => new MrrMovementPoint(
                    Month: m.Month,
                    MrrStart: hideMrrStart ? 0m : m.MrrStart,
                    MrrEnd: hideMrrEnd ? 0m : m.MrrEnd,
                    New: hideMrrNew ? 0m : m.New,
                    Expansion: hideMrrExpansion ? 0m : m.Expansion,
                    Contraction: hideMrrContraction ? 0m : m.Contraction,
                    Churn: hideMrrChurn ? 0m : m.Churn,
                    Reactivation: hideMrrReactivation ? 0m : m.Reactivation,
                    NetChange: hideNetChange ? 0m : m.NetChange
                ))
                .ToList();

        IReadOnlyList<TenantHealthScoreResponse> healthScores = hideHealthSection
            ? Array.Empty<TenantHealthScoreResponse>()
            : data
                .HealthScores.Select(h =>
                    h with
                    {
                        TenantId = hideTenantId ? null : h.TenantId,
                        TenantName = hideTenantName ? RedactedPlaceholder : h.TenantName,
                        TenantCode = hideTenantCode ? string.Empty : h.TenantCode,
                        HealthScore = hideHealthScore ? 0m : h.HealthScore,
                        PreviousHealthScore = hideHealthScore ? 0m : h.PreviousHealthScore,
                        ScoreChange = hideHealthScore ? 0m : h.ScoreChange,
                        RiskLevel = hideRiskLevel ? RedactedPlaceholder : h.RiskLevel,
                        CurrentMrr = hideCurrentMrr ? 0m : h.CurrentMrr,
                        ActiveSubscriptions = hideActiveSubs ? 0 : h.ActiveSubscriptions,
                        ActiveUserCount = hideActiveUsers ? 0 : h.ActiveUserCount,
                        TotalUserCount = hideTotalUsers ? 0 : h.TotalUserCount,
                        AdminLoginCount = hideAdminLogins ? 0 : h.AdminLoginCount,
                        Currency = hideCurrency ? string.Empty : h.Currency,
                    }
                )
                .ToList();

        return new AnalyticsExportData
        {
            GeneratedAt = data.GeneratedAt,
            GeneratedBy = hideGeneratedBy ? string.Empty : data.GeneratedBy,
            Currency = hideCurrency ? string.Empty : data.Currency,
            PeriodFrom = hidePeriodFrom ? null : data.PeriodFrom,
            PeriodTo = hidePeriodTo ? null : data.PeriodTo,
            CurrentMrr = hideCurrentMrr ? 0m : data.CurrentMrr,
            CurrentArr = hideCurrentArr ? 0m : data.CurrentArr,
            Arpu = hideArpu ? 0m : data.Arpu,
            ActiveSubscriptions = hideActiveSubs ? 0 : data.ActiveSubscriptions,
            TrialSubscriptions = hideTrialSubs ? 0 : data.TrialSubscriptions,
            TrialConversionRate = hideTrialConv ? 0m : data.TrialConversionRate,
            ChurnRate = hideChurnRate ? 0m : data.ChurnRate,
            NetRevenueRetention = hideNrr ? 0m : data.NetRevenueRetention,
            MrrMovements = movements,
            CohortRows = hideCohorts ? Array.Empty<CohortRow>() : data.CohortRows,
            HealthScores = healthScores,
            ForecastPoints = hideForecast ? Array.Empty<ForecastPoint>() : data.ForecastPoints,
            ProjectedMrr3Months = hideProj3 ? 0m : data.ProjectedMrr3Months,
            ProjectedMrr6Months = hideProj6 ? 0m : data.ProjectedMrr6Months,
            ProjectedMrr12Months = hideProj12 ? 0m : data.ProjectedMrr12Months,
        };
    }

    private static bool IsAny(IReadOnlySet<string> restricted, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (restricted.Contains(key))
            {
                return true;
            }
        }

        return false;
    }
}
