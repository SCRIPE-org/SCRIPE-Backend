using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for managing tenant Stripe Connect accounts.
/// </summary>
public interface ITenantStripeAccountRepository
{
    /// <summary>Get a tenant's Stripe Connect account by TenantId.</summary>
    Task<TenantStripeAccount?> GetByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get a tenant's Stripe Connect account by Stripe Account ID (acct_xxx).</summary>
    Task<TenantStripeAccount?> GetByStripeAccountIdAsync(
        string stripeAccountId,
        CancellationToken ct = default
    );

    /// <summary>Get a tenant's Stripe Connect account by its entity ID.</summary>
    Task<TenantStripeAccount?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Create a new Stripe Connect account record.</summary>
    Task<TenantStripeAccount> AddAsync(TenantStripeAccount account, CancellationToken ct = default);

    /// <summary>Update an existing Stripe Connect account.</summary>
    void Update(TenantStripeAccount account);

    /// <summary>Check if a tenant already has a connected Stripe account.</summary>
    Task<bool> ExistsByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get all connected accounts with pagination.</summary>
    Task<(IReadOnlyList<TenantStripeAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        ConnectOnboardingStatus? status = null,
        CancellationToken ct = default
    );

    /// <summary>Get account counts by status (SQL-level aggregation — no in-memory loading).</summary>
    Task<(int Total, int Active, int PendingOnboarding, int Disabled)> GetAccountStatusCountsAsync(
        CancellationToken ct = default
    );
}
