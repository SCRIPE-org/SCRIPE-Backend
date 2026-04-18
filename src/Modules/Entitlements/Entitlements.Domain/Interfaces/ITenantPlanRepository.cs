using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository interface for Tenant Plans (Tier 2).
/// Scoped to the tenant that owns the plan — callers must enforce TenantId filtering.
/// </summary>
public interface ITenantPlanRepository : IRepository<TenantPlan, Guid>
{
    /// <summary>
    /// Get paginated list of plans for a specific tenant.
    /// </summary>
    Task<(IReadOnlyList<TenantPlan> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a plan with all its feature definitions loaded.
    /// </summary>
    Task<TenantPlan?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get a plan with features, prices, and versions loaded (for publish operations).
    /// </summary>
    Task<TenantPlan?> GetWithFeaturesAndPricesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get all active, public plans for a tenant (for display on pricing pages).
    /// </summary>
    Task<IReadOnlyList<TenantPlan>> GetPublicActivePlansAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Count active subscribers on a plan (used to block deletion of plans in use).
    /// </summary>
    Task<int> CountActiveSubscribersAsync(Guid planId, CancellationToken ct = default);

    /// <summary>
    /// Check whether a plan name already exists for a tenant (for uniqueness validation).
    /// </summary>
    Task<bool> NameExistsAsync(
        Guid tenantId,
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
