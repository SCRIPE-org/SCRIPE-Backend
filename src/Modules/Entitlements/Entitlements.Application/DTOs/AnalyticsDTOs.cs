namespace Entitlements.Application.DTOs;

// ── Revenue Analytics DTOs ──────────────────────────────────────

/// <summary>
/// Main analytics overview response with KPIs and date range.
/// </summary>
public record AnalyticsOverviewResponse
{
    // ── Current KPIs ──
    public decimal CurrentMrr { get; init; }
    public decimal CurrentArr { get; init; }
    public decimal Arpu { get; init; }
    public int ActiveSubscriptions { get; init; }
    public int TrialSubscriptions { get; init; }
    public decimal TrialConversionRate { get; init; }
    public decimal ChurnRate { get; init; }
    public decimal NetRevenueDelta { get; init; }
    public decimal NetRevenueDeltaPercent { get; init; }
    public string Currency { get; init; } = "USD";

    // ── Period Comparison ──
    public decimal PreviousMrr { get; init; }
    public decimal MrrGrowthPercent { get; init; }
    public int NewSubscriptionsThisPeriod { get; init; }
    public int ChurnedSubscriptionsThisPeriod { get; init; }
    public decimal TotalRevenueThisPeriod { get; init; }

    // ── Monthly Trend (for sparkline charts) ──
    public IReadOnlyList<MonthlyMrrPoint> MrrTrend { get; init; } = Array.Empty<MonthlyMrrPoint>();
}

/// <summary>
/// Defines utility methods and parameters for the Monthly Mrr Point component within the identity, billing, or system layers.
/// </summary>
public record MonthlyMrrPoint(DateTime Month, decimal Mrr, decimal Revenue, int ActiveCount);

/// <summary>
/// MRR movement waterfall by month: new, expansion, contraction, churn, reactivation.
/// </summary>
public record MrrMovementResponse
{
    public IReadOnlyList<MrrMovementPoint> Movements { get; init; } =
        Array.Empty<MrrMovementPoint>();
    public decimal TotalNewMrr { get; init; }
    public decimal TotalExpansionMrr { get; init; }
    public decimal TotalContractionMrr { get; init; }
    public decimal TotalChurnMrr { get; init; }
    public decimal TotalReactivationMrr { get; init; }
    public decimal NetMrrChange { get; init; }
    public string Currency { get; init; } = "USD";
}

/// <summary>
/// Defines utility methods and parameters for the Mrr Movement Point component within the identity, billing, or system layers.
/// </summary>
public record MrrMovementPoint(
    DateTime Month,
    decimal MrrStart,
    decimal MrrEnd,
    decimal New,
    decimal Expansion,
    decimal Contraction,
    decimal Churn,
    decimal Reactivation,
    decimal NetChange
);

/// <summary>
/// Cohort retention matrix: rows = signup month, columns = months since signup.
/// </summary>
public record CohortAnalysisResponse
{
    public IReadOnlyList<CohortRow> Cohorts { get; init; } = Array.Empty<CohortRow>();
    public int MaxMonthsTracked { get; init; }
}

/// <summary>
/// Defines utility methods and parameters for the Cohort Row component within the identity, billing, or system layers.
/// </summary>
public record CohortRow(
    DateTime CohortMonth,
    int InitialCount,
    IReadOnlyList<CohortCell> Retention
);

/// <summary>
/// Defines utility methods and parameters for the Cohort Cell component within the identity, billing, or system layers.
/// </summary>
public record CohortCell(int MonthIndex, int ActiveCount, decimal RetentionPercent);

/// <summary>
/// LTV prediction by edition.
/// </summary>
public record LtvAnalysisResponse
{
    public IReadOnlyList<EditionLtv> Editions { get; init; } = Array.Empty<EditionLtv>();
}

/// <summary>
/// Defines utility methods and parameters for the Edition Ltv component within the identity, billing, or system layers.
/// </summary>
public record EditionLtv(
    string EditionId,
    string EditionName,
    decimal AverageLtv,
    decimal AverageMonthlyRevenue,
    decimal AverageLifetimeMonths,
    int TotalSubscriptions,
    bool InsufficientData
);

/// <summary>
/// Revenue forecast with confidence band.
/// </summary>
public record RevenueForecastResponse
{
    public IReadOnlyList<ForecastPoint> Historical { get; init; } = Array.Empty<ForecastPoint>();
    public IReadOnlyList<ForecastPoint> Projected { get; init; } = Array.Empty<ForecastPoint>();
    public decimal ProjectedMrr3Months { get; init; }
    public decimal ProjectedMrr6Months { get; init; }
    public decimal ProjectedMrr12Months { get; init; }
    public decimal ConfidenceLevel { get; init; }
    public string Currency { get; init; } = "USD";
}

/// <summary>
/// Defines utility methods and parameters for the Forecast Point component within the identity, billing, or system layers.
/// </summary>
public record ForecastPoint(DateTime Month, decimal Mrr, decimal? UpperBound, decimal? LowerBound);

/// <summary>
/// Tenant health score summary.
/// </summary>
public record TenantHealthScoreResponse
{
    public string? TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public string TenantCode { get; init; } = string.Empty;
    public decimal HealthScore { get; init; }
    public decimal PreviousHealthScore { get; init; }
    public decimal ScoreChange { get; init; }
    public string RiskLevel { get; init; } = "Healthy"; // Healthy, Moderate, AtRisk
    public decimal PaymentScore { get; init; }
    public decimal ActivityScore { get; init; }
    public decimal GrowthScore { get; init; }

    // ── Key Metrics ──
    public decimal CurrentMrr { get; init; }
    public int ActiveSubscriptions { get; init; }
    public int AdminLoginCount { get; init; }
    public int ActiveUserCount { get; init; }
    public int TotalUserCount { get; init; }
    public string Currency { get; init; } = "USD";
}

/// <summary>
/// Paged list of tenant health scores.
/// </summary>
public record TenantHealthScoresPagedResponse
{
    public IReadOnlyList<TenantHealthScoreResponse> Items { get; init; } =
        Array.Empty<TenantHealthScoreResponse>();
    public int TotalCount { get; init; }
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int AtRiskCount { get; init; }
    public int ModerateCount { get; init; }
    public int HealthyCount { get; init; }
}

/// <summary>
/// Report preference response.
/// </summary>
public record ReportPreferenceResponse
{
    public string Cadence { get; init; } = "None";
    public string Email { get; init; } = string.Empty;
    public bool IncludeTenantBreakdown { get; init; } = true;
    public bool IncludeCohortAnalysis { get; init; } = true;
    public bool IncludeHealthScores { get; init; } = true;
    public bool IncludeForecasting { get; init; } = true;
    public string Currency { get; init; } = "USD";
    public DateTime? LastSentAt { get; init; }
}

/// <summary>
/// Update report preference request.
/// </summary>
public record UpdateReportPreferenceRequest(
    string Cadence,
    string? Email,
    bool IncludeTenantBreakdown,
    bool IncludeCohortAnalysis,
    bool IncludeHealthScores,
    bool IncludeForecasting,
    string Currency
)
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Export analytics request.
/// </summary>
public record ExportAnalyticsRequest(
    string Format, // CSV, XLSX, PDF, JSON
    DateTime? From,
    DateTime? To,
    string? TenantId,
    bool IncludeMrrMovement,
    bool IncludeCohort,
    bool IncludeHealth,
    bool IncludeForecast
);

/// <summary>
/// Aggregated analytics data for export generation.
/// </summary>
public class AnalyticsExportData
{
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
    public string GeneratedBy { get; init; } = string.Empty;
    public string Currency { get; init; } = "USD";
    public DateTime? PeriodFrom { get; init; }
    public DateTime? PeriodTo { get; init; }

    // Overview KPIs
    public decimal CurrentMrr { get; init; }
    public decimal CurrentArr { get; init; }
    public decimal Arpu { get; init; }
    public int ActiveSubscriptions { get; init; }
    public int TrialSubscriptions { get; init; }
    public decimal TrialConversionRate { get; init; }
    public decimal ChurnRate { get; init; }
    public decimal NetRevenueRetention { get; init; }

    // MRR Movement (optional)
    public IReadOnlyList<MrrMovementPoint> MrrMovements { get; set; } =
        Array.Empty<MrrMovementPoint>();

    // Cohort Data (optional)
    public IReadOnlyList<CohortRow> CohortRows { get; set; } = Array.Empty<CohortRow>();

    // Health Scores (optional)
    public IReadOnlyList<TenantHealthScoreResponse> HealthScores { get; set; } =
        Array.Empty<TenantHealthScoreResponse>();

    // Forecast (optional)
    public IReadOnlyList<ForecastPoint> ForecastPoints { get; set; } = Array.Empty<ForecastPoint>();
    public decimal ProjectedMrr3Months { get; init; }
    public decimal ProjectedMrr6Months { get; init; }
    public decimal ProjectedMrr12Months { get; init; }
}

/// <summary>
/// On-demand analytics report generation request.
/// </summary>
public record GenerateAnalyticsReportRequest(
    DateTime? From,
    DateTime? To,
    string? TenantId,
    string Currency
);
