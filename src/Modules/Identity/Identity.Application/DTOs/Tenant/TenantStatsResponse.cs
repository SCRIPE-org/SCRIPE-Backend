namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO containing statistics for a tenant.
/// Used in the tenant detail page dashboard cards.
/// </summary>
public sealed record TenantStatsResponse
{
    /// <summary>Number of operational users assigned to this tenant</summary>
    public int UsersCount { get; init; }

    /// <summary>Number of roles defined for this tenant</summary>
    public int RolesCount { get; init; }

    /// <summary>Number of direct child tenants (sub-tenants)</summary>
    public int SubTenantsCount { get; init; }

    /// <summary>Number of permissions available to this tenant</summary>
    public int PermissionsCount { get; init; }

    // ── Subscription stats (from Entitlements via ISubscriptionPricingSummary) ──

    /// <summary>Name of the tenant's current edition</summary>
    public string? EditionName { get; init; }

    /// <summary>Subscription billing currency code</summary>
    public string? SubscriptionCurrency { get; init; }

    /// <summary>Total subscription amount in billing currency</summary>
    public decimal? SubscriptionAmount { get; init; }

    /// <summary>Total subscription amount normalized to USD</summary>
    public decimal? SubscriptionAmountUsd { get; init; }

    /// <summary>Billing cycle (Monthly, Yearly, Lifetime)</summary>
    public string? SubscriptionBillingCycle { get; init; }

    /// <summary>Current subscription status</summary>
    public string? SubscriptionStatus { get; init; }

    /// <summary>Subscription end date</summary>
    public DateTime? SubscriptionEndDate { get; init; }

    /// <summary>Number of feature overrides with cost adjustments</summary>
    public int OverrideCount { get; init; }
}
