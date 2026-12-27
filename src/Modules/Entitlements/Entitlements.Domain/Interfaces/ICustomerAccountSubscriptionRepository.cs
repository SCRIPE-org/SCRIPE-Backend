using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling customer account subscription repository actions.
/// </summary>
public interface ICustomerAccountSubscriptionRepository : IRepository<CustomerAccountSubscription, Guid>
{
    /// <summary>
    /// Get paginated list of customer account subscriptions, scoped to a tenant.
    /// </summary>
    Task<(IReadOnlyList<CustomerAccountSubscription> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CustomerAccountSubscriptionStatus? status = null,
        Guid? planId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get the active subscription for a specific user within a tenant.
    /// A user can only have one active subscription per tenant.
    /// Returns null if the user has no active or trial subscription.
    /// </summary>
    Task<CustomerAccountSubscription?> GetActiveForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all subscriptions for a user across all plans in a tenant (including history).
    /// </summary>
    Task<IReadOnlyList<CustomerAccountSubscription>> GetAllForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get subscriptions that have expired and not been renewed (for cleanup/notification jobs).
    /// </summary>
    Task<IReadOnlyList<CustomerAccountSubscription>> GetExpiredAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get subscriptions whose trial period has ended (for conversion reminders).
    /// </summary>
    Task<IReadOnlyList<CustomerAccountSubscription>> GetExpiredTrialsAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count active subscribers (Active + Trial) on a specific plan.
    /// </summary>
    Task<int> CountActiveByPlanAsync(Guid planId, CancellationToken ct = default);

    /// <summary>
    /// Batch-counts active subscribers (Active, Trial, Free) grouped by plan ID with Oracle-safe IN chunking.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>?> CountActiveByPlanIdsAsync(
        IReadOnlyCollection<Guid> planIds,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, int>?>(null);

    /// <summary>
    /// Get an existing PendingPayment subscription for a user within a tenant.
    /// Used to prevent duplicate self-service checkout records.
    /// </summary>
    Task<CustomerAccountSubscription?> GetPendingForCustomerAccountAsync(
        Guid customerAccountId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get active Paymob customer account subscriptions due for renewal within the billing window.
    /// Used exclusively by PaymobRecurringBillingJob to charge saved card tokens.
    /// Returns: Status = Active, PaymentMethod = "paymob", IsAutoRenew = true,
    ///   ExpiresAt &lt;= renewalWindowEnd, ExternalRef (card token) is not null.
    /// </summary>
    Task<IReadOnlyList<CustomerAccountSubscription>> GetPaymobCustomerAccountSubscriptionsDueForRenewalAsync(
        DateTime renewalWindowEnd,
        CancellationToken ct = default
    );
}
