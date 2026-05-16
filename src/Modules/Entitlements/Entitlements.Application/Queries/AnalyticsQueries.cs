using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

// ── Revenue Analytics Queries ────────────────────────────────────

/// <summary>
/// Get analytics overview KPIs for a date range.
/// TenantId = null → platform-wide analytics.
/// </summary>
public sealed record GetRevenueAnalyticsQuery(
    DateTime? From,
    DateTime? To,
    Guid? TenantId
) : IRequest<Result<AnalyticsOverviewResponse>>;

/// <summary>
/// Get MRR movement waterfall by month.
/// </summary>
public sealed record GetMrrMovementQuery(
    DateTime? From,
    DateTime? To,
    Guid? TenantId
) : IRequest<Result<MrrMovementResponse>>;

/// <summary>
/// Get cohort retention matrix.
/// </summary>
public sealed record GetCohortAnalysisQuery(
    DateTime? CohortStart,
    DateTime? CohortEnd,
    Guid? TenantId
) : IRequest<Result<CohortAnalysisResponse>>;

/// <summary>
/// Get LTV prediction by edition.
/// </summary>
public sealed record GetLtvByEditionQuery(
    Guid? TenantId
) : IRequest<Result<LtvAnalysisResponse>>;

/// <summary>
/// Get revenue forecast (linear regression projection).
/// </summary>
public sealed record GetRevenueForecastQuery(
    int ForecastMonths,   // 3, 6, or 12
    Guid? TenantId
) : IRequest<Result<RevenueForecastResponse>>;

/// <summary>
/// Get tenant health scores (paginated).
/// </summary>
public sealed record GetTenantHealthScoresQuery(
    int Page,
    int PageSize,
    string? SortBy,
    bool SortDesc,
    decimal? MinHealthScore,
    decimal? MaxHealthScore
) : IRequest<Result<TenantHealthScoresPagedResponse>>;

/// <summary>
/// Get detailed health breakdown for a single tenant.
/// </summary>
public sealed record GetTenantHealthByIdQuery(
    Guid TenantId
) : IRequest<Result<TenantHealthScoreResponse>>;

/// <summary>
/// Get admin's report preference.
/// </summary>
public sealed record GetReportPreferenceQuery() : IRequest<Result<ReportPreferenceResponse>>;

/// <summary>
/// Update admin's report preference.
/// </summary>
public sealed record UpdateReportPreferenceCommand(
    string Cadence,
    string? Email,
    bool IncludeTenantBreakdown,
    bool IncludeCohortAnalysis,
    bool IncludeHealthScores,
    bool IncludeForecasting,
    string Currency
) : IRequest<Result<ReportPreferenceResponse>>;

/// <summary>
/// Export analytics data in requested format (CSV, XLSX, PDF).
/// Returns file bytes.
/// </summary>
public sealed record ExportAnalyticsCommand(
    string Format,
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    bool IncludeMrrMovement,
    bool IncludeCohort,
    bool IncludeHealth,
    bool IncludeForecast
) : IRequest<Result<byte[]>>;

/// <summary>
/// Generate on-demand analytics PDF report.
/// Returns file bytes with all analytics sections.
/// </summary>
public sealed record GenerateAnalyticsReportCommand(
    DateTime? From,
    DateTime? To,
    Guid? TenantId,
    string Currency
) : IRequest<Result<byte[]>>;

