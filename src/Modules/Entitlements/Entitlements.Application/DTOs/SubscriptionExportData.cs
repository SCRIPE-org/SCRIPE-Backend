
using Core.Application.DTOs;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Aggregated data for professional subscription export reports.
/// Contains raw subscription rows + computed KPIs and distribution stats.
/// </summary>
public sealed class SubscriptionExportData
{
    // â”€â”€â”€ Filter Metadata â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public string? FilterStatus { get; init; }
    public string? FilterType { get; init; }
    public string? FilterEdition { get; init; }
    public string? DisplayCurrency { get; init; }
    public DateTime? FilterDateFrom { get; init; }
    public DateTime? FilterDateTo { get; init; }
    public int? FilterExpiringInDays { get; init; }
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
    public string? GeneratedBy { get; init; }

    // â”€â”€â”€ Raw Data â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public IReadOnlyList<SubscriptionExportRow> Rows { get; init; } = [];

    // â”€â”€â”€ Summary Statistics â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public int TotalSubscriptions { get; init; }
    public int ActiveCount { get; init; }
    public int TrialingCount { get; init; }
    public int SuspendedCount { get; init; }
    public int CanceledCount { get; init; }
    public decimal TotalMRR { get; init; }
    public decimal TotalRevenue { get; init; }
    public decimal TotalRefunded { get; init; }
    public decimal NetRevenue { get; init; }

    // â”€â”€â”€ Distribution Analytics â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public IReadOnlyList<StatusDistribution> StatusDistribution { get; init; } = [];
    public IReadOnlyList<TypeDistribution> TypeDistribution { get; init; } = [];
    public IReadOnlyList<CurrencyDistribution> CurrencyDistribution { get; init; } = [];
    public IReadOnlyList<EditionDistribution> EditionDistribution { get; init; } = [];
}

/// <summary>Flat row for subscription export.</summary>
/// <summary>
/// Represents the SubscriptionExportRow type.
/// </summary>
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
    // â”€â”€ Refund â”€â”€
    string? RefundType,
    decimal? RefundAmount,
    DateTime? RefundedAt
);

/// <summary>
/// Defines utility methods and parameters for the Status Distribution component within the identity, billing, or system layers.
/// </summary>
public sealed record StatusDistribution(string Status, int Count, double Percentage);

/// <summary>
/// Defines utility methods and parameters for the Type Distribution component within the identity, billing, or system layers.
/// </summary>
public sealed record TypeDistribution(string Type, int Count, double Percentage);

/// <summary>
/// Defines utility methods and parameters for the Currency Distribution component within the identity, billing, or system layers.
/// </summary>
public sealed record CurrencyDistribution(string Currency, int Count, decimal TotalAmount);

/// <summary>
/// Defines utility methods and parameters for the Edition Distribution component within the identity, billing, or system layers.
/// </summary>
public sealed record EditionDistribution(string EditionName, int Count, decimal TotalRevenue);
