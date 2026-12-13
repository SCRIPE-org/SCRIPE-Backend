using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// TenantSubscription repository interface.
/// </summary>
public interface ISubscriptionRepository : IRepository<TenantSubscription, Guid>
{
    /// <summary>Get the active base subscription for a tenant (should be at most one).</summary>
    Task<TenantSubscription?> GetActiveBaseAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get the PendingPayment base subscription for a tenant.
    /// GAP-M7: Used by ChangeEditionCommandHandler to cancel a pending payment before
    /// creating a new subscription, preventing double-activation on webhook fire.
    /// </summary>
    Task<TenantSubscription?> GetPendingPaymentBaseAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get all active subscriptions for a tenant (base + trials + add-ons).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetActiveForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get all subscriptions for a tenant (including expired/canceled for history).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetAllForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get subscriptions past their end date (for reconciliation job).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetExpiredSubscriptionsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Get active subscriptions past their grace period end date.</summary>
    Task<IReadOnlyList<TenantSubscription>> GetExpiredGracePeriodsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Get all subscriptions in Trialing status (for notification job).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetTrialSubscriptionsAsync(
        CancellationToken ct = default
    );

    /// <summary>Get all expired trial subscriptions within a date range (for re-engagement).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetExpiredTrialSubscriptionsAsync(
        DateTime expiredAfter,
        CancellationToken ct = default
    );

    /// <summary>Get all active subscriptions for a given edition (for version rollout sync).</summary>
    Task<IReadOnlyList<TenantSubscription>> GetActiveSubscriptionsByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get active base subscriptions for multiple tenants in one query (avoids N+1).
    /// Used by ISubscriptionPricingSummary.GetForTenantsAsync for tenant list pages.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetActiveBaseForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get ALL active subscriptions across all tenants (Active + Trialing).
    /// Used for platform-wide dashboard KPI calculations (MRR, subscriber counts).
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetAllActiveAsync(CancellationToken ct = default);

    /// <summary>
    /// Get active subscriptions (Active + Trialing) scoped strictly to the specified tenant IDs.
    /// Used for tenant-scoped and hierarchy-scoped dashboard KPI calculations.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetActiveByTenantIdsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get ALL subscriptions across all tenants regardless of status (Active, Trialing, Suspended, Canceled, Expired).
    /// Used for global overview, exports, and KPI calculations that need full lifecycle data.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetAllSubscriptionsAsync(
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a bounded, <c>AsNoTracking</c> page of commercial subscriptions (excluding internal editions
    /// and internal tenants) with optional SQL-pushed status, type, edition, date range, and expiry filters.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetCommercialSubscriptionsPagedAsync(
        string? statusFilter,
        string? typeFilter,
        string? editionFilter,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find a subscription by its Stripe subscription ID (sub_xxx).
    /// Used by webhook handler — direct indexed lookup avoids N+1.
    /// </summary>
    Task<TenantSubscription?> GetByGatewaySubscriptionIdAsync(
        string gatewaySubscriptionId,
        CancellationToken ct = default
    );

    // ── SEC-02: Aggregate queries for dashboard (avoid loading all rows into memory) ──

    /// <summary>Count active subscriptions (Status = Active, IsActive = true). tenantId null = platform-wide.</summary>
    Task<int> CountActiveAsync(Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>Count trial subscriptions (Status = Trialing, IsActive = true). tenantId null = platform-wide.</summary>
    Task<int> CountTrialingAsync(Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>Count subscriptions cancelled in the last N days. tenantId null = platform-wide.</summary>
    Task<int> CountCancelledSinceAsync(
        DateTime since,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Compute MRR from active subscriptions at the DB level. tenantId null = platform-wide.
    /// Formula: SUM(Monthly.TotalAmount) + SUM(Yearly.TotalAmount / 12)
    /// </summary>
    Task<decimal> ComputeMrrAsync(Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>
    /// Get edition breakdown (active sub counts + revenue grouped by EditionId).
    /// Returns (EditionId, Count, Revenue) tuples.
    /// </summary>
    Task<IReadOnlyList<(Guid EditionId, int Count, decimal Revenue)>> GetEditionBreakdownAsync(
        CancellationToken ct = default
    );

    /// <summary>
    /// Get monthly new subscription counts for the last N months (for trend chart).
    /// Returns (Month, Count) tuples.
    /// </summary>
    Task<IReadOnlyList<(DateTime Month, int Count)>> GetMonthlyNewSubscriptionCountsAsync(
        int months,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all subscriptions in PastDue status (for dunning notification job).
    /// Includes Edition navigation property for grace period and name resolution.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetPastDueSubscriptionsAsync(
        CancellationToken ct = default
    );

    /// <summary>Load one tracked Paymob subscription with edition settings for renewal processing.</summary>
    Task<TenantSubscription?> GetPaymobSubscriptionForRenewalAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get active Paymob tenant subscriptions due for renewal within the given window.
    /// Used exclusively by PaymobRecurringBillingJob to charge saved card tokens.
    /// Returns subscriptions where: PaymentGateway = Paymob, Status = Active,
    ///   EndDate &lt;= renewalWindowEnd, and GatewayCustomerId is not null.
    /// </summary>
    Task<IReadOnlyList<TenantSubscription>> GetPaymobSubscriptionsDueForRenewalAsync(
        DateTime renewalWindowEnd,
        CancellationToken ct = default
    );

    /// <summary>
    /// Detaches an unsaved/rolled-back tracked subscription from the change tracker before
    /// execution-strategy retries replay creation logic.
    /// </summary>
    void Detach(TenantSubscription entity) { }
}
