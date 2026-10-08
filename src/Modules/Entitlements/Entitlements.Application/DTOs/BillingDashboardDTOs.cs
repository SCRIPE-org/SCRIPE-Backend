

namespace Entitlements.Application.DTOs;

/// <summary>
/// Billing dashboard response â€” all KPIs computed server-side.
/// MRR, ARR, churn rate, active/trial/cancelled counts, and revenue trend by month.
/// </summary>
public record BillingDashboardResponse(
    /// <summary>Monthly Recurring Revenue â€” sum of all active monthly + proportional yearly.</summary>
    decimal Mrr,
    /// <summary>Annual Recurring Revenue â€” MRR Ã— 12.</summary>
    decimal Arr,
    /// <summary>Total revenue collected from all paid invoices (lifetime).</summary>
    decimal TotalRevenue,
    /// <summary>Count of subscriptions with Active status.</summary>
    int ActiveSubscriptions,
    /// <summary>Count of subscriptions with Trialing status.</summary>
    int TrialSubscriptions,
    /// <summary>Count of subscriptions cancelled in the last 30 days.</summary>
    int CancelledLast30Days,
    /// <summary>Churn rate (%) = cancelled last 30d Ã· active at start of period Ã— 100.</summary>
    decimal ChurnRate,
    /// <summary>Revenue trend aggregated by month (last 12 months).</summary>
    IReadOnlyList<MonthlyRevenuePoint> RevenueTrend,
    /// <summary>Breakdown of active subscriptions by edition name.</summary>
    IReadOnlyList<EditionBreakdownItem> EditionBreakdown,
    /// <summary>Primary currency used for the dashboard values.</summary>
    string Currency
);

/// <summary>A single month-revenue data point for the trend chart.</summary>
/// <summary>
/// Represents the MonthlyRevenuePoint type.
/// </summary>
public record MonthlyRevenuePoint(
    /// <summary>Month label, e.g. "2026-01".</summary>
    string Month,
    /// <summary>Total revenue collected in this month.</summary>
    decimal Revenue,
    /// <summary>Number of new subscriptions created in this month.</summary>
    int NewSubscriptions
);

/// <summary>Breakdown item showing active subscriptions per edition.</summary>
/// <summary>
/// Represents the EditionBreakdownItem type.
/// </summary>
public record EditionBreakdownItem(
    string EditionId,
    string EditionName,
    int ActiveCount,
    decimal Revenue
);
