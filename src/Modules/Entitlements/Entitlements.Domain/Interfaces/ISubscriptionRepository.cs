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
}
