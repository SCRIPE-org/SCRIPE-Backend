

namespace Entitlements.Application.DTOs;

/// <summary>Full subscription dashboard analytics.</summary>
/// <summary>
/// Represents the SubscriptionDashboardResponse type.
/// </summary>
public sealed record SubscriptionDashboardResponse(
    /// <summary>Monthly Recurring Revenue in USD.</summary>
    decimal TotalMrrUsd,
    /// <summary>Annual Recurring Revenue in USD.</summary>
    decimal TotalArrUsd,
    /// <summary>Count of active (paid) subscriptions.</summary>
    int TotalActiveSubscriptions,
    /// <summary>Count of subscriptions in trial.</summary>
    int TrialSubscriptions,
    /// <summary>Subscriptions expiring in the next 30 days.</summary>
    int ExpiringSoon30d,
    /// <summary>Revenue breakdown by edition.</summary>
    List<RevenueByEditionDto> RevenueByEdition,
    /// <summary>Revenue breakdown by currency.</summary>
    List<RevenueByCurrencyDto> RevenueByCurrency,
    /// <summary>Subscription growth trend (last 12 months).</summary>
    List<SubscriptionGrowthDto> GrowthTrend,
    /// <summary>Count per subscription status.</summary>
    List<SubscriptionStatusCountDto> StatusDistribution,
    /// <summary>Percentage of trials that converted to paid.</summary>
    decimal TrialConversionRate,
    /// <summary>30-day rolling churn rate.</summary>
    decimal ChurnRate30d
);

/// <summary>Revenue for a single edition.</summary>
/// <summary>
/// Represents the RevenueByEditionDto type.
/// </summary>
public sealed record RevenueByEditionDto(
    string EditionName,
    decimal AmountUsd,
    int SubscriptionCount
);

/// <summary>Revenue in a single currency.</summary>
/// <summary>
/// Represents the RevenueByCurrencyDto type.
/// </summary>
public sealed record RevenueByCurrencyDto(
    string CurrencyCode,
    decimal TotalInCurrency,
    decimal TotalInUsd,
    int Count
);

/// <summary>Monthly subscription growth data point.</summary>
/// <summary>
/// Represents the SubscriptionGrowthDto type.
/// </summary>
public sealed record SubscriptionGrowthDto(string Month, int New, int Canceled, int Net);

/// <summary>Count per subscription status.</summary>
/// <summary>
/// Represents the SubscriptionStatusCountDto type.
/// </summary>
public sealed record SubscriptionStatusCountDto(string Status, int Count);
