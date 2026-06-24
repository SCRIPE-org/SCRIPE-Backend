
using Core.Application.DTOs;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Aggregated data for professional subscription export reports.
/// Contains raw subscription rows + computed KPIs and distribution stats.
/// </summary>
public sealed class SubscriptionExportData
{
    // ─── Filter Metadata ──────────────────────────────────
    public string? FilterStatus { get; init; }
    public string? FilterType { get; init; }
    public string? FilterEdition { get; init; }
    public string? DisplayCurrency { get; init; }
    public DateTime? FilterDateFrom { get; init; }
    public DateTime? FilterDateTo { get; init; }
    public int? FilterExpiringInDays { get; init; }
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
    public string? GeneratedBy { get; init; }

    // ─── Raw Data ─────────────────────────────────────────
    public IReadOnlyList<SubscriptionExportRow> Rows { get; init; } = [];

    // ─── Summary Statistics ───────────────────────────────
    public int TotalSubscriptions { get; init; }
    public int ActiveCount { get; init; }
    public int TrialingCount { get; init; }
    public int SuspendedCount { get; init; }
    public int CanceledCount { get; init; }
    public decimal TotalMRR { get; init; }
    public decimal TotalRevenue { get; init; }
    public decimal TotalRefunded { get; init; }
    public decimal NetRevenue { get; init; }

    // ─── Distribution Analytics ───────────────────────────
    public IReadOnlyList<StatusDistribution> StatusDistribution { get; init; } = [];
    public IReadOnlyList<TypeDistribution> TypeDistribution { get; init; } = [];
    public IReadOnlyList<CurrencyDistribution> CurrencyDistribution { get; init; } = [];
    public IReadOnlyList<EditionDistribution> EditionDistribution { get; init; } = [];
}

/// <summary>Flat row for subscription export.</summary>
public sealed record SubscriptionExportRow(
    int Index,
    string TenantName,
    string EditionName,
    string Status,
    string Type,
    string Currency,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    string? PromotionName,
    decimal PromotionDiscount,
    DateTime StartDate,
    DateTime? EndDate,
    bool IsDowngraded,
    string ExpiryBehavior,
    DateTime CreatedAt,
    int? DaysUntilExpiry,
    // ── Refund ──
    string? RefundType,
    decimal? RefundAmount,
    DateTime? RefundedAt
);

/// <summary>
/// Defines the Status Distribution type in the Entitlements module.
/// </summary>
public sealed record StatusDistribution(string Status, int Count, double Percentage);

/// <summary>
/// Defines the Type Distribution type in the Entitlements module.
/// </summary>
public sealed record TypeDistribution(string Type, int Count, double Percentage);

/// <summary>
/// Defines the Currency Distribution type in the Entitlements module.
/// </summary>
public sealed record CurrencyDistribution(string Currency, int Count, decimal TotalAmount);

/// <summary>
/// Defines the Edition Distribution type in the Entitlements module.
/// </summary>
public sealed record EditionDistribution(string EditionName, int Count, decimal TotalRevenue);
