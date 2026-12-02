using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling tenant plan repository actions.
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

    /// <summary>
    /// Soft-delete all feature assignments for a plan.
    /// Uses explicit property set to avoid EF change tracker concurrency issues.
    /// </summary>
    Task SoftDeleteFeaturesAsync(Guid planId, CancellationToken ct = default);

    /// <summary>
    /// Soft-delete all price records for a plan.
    /// Uses explicit property set to avoid EF change tracker concurrency issues.
    /// </summary>
    Task SoftDeletePricesAsync(Guid planId, CancellationToken ct = default);

    /// <summary>
    /// Add a feature assignment directly via DbSet (bypasses tracked collection).
    /// </summary>
    Task AddFeatureAsync(TenantPlanFeature feature, CancellationToken ct = default);

    /// <summary>
    /// Add a price record directly via DbSet (bypasses tracked collection).
    /// </summary>
    Task AddPriceAsync(TenantPlanPrice price, CancellationToken ct = default);

    /// <summary>
    /// Archive all currently-published versions for a plan (set status = Archived).
    /// Uses direct query to avoid EF tracker concurrency issues.
    /// </summary>
    Task ArchivePublishedVersionsAsync(Guid planId, CancellationToken ct = default);

    /// <summary>
    /// Add a version directly via DbSet (bypasses tracked collection).
    /// </summary>
    Task AddVersionAsync(TenantPlanVersion version, CancellationToken ct = default);

    /// <summary>
    /// Read feature assignments for snapshot (AsNoTracking — safe for serialization).
    /// </summary>
    Task<IReadOnlyList<TenantPlanFeature>> GetFeaturesForSnapshotAsync(
        Guid planId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Read price records for snapshot (AsNoTracking — safe for serialization).
    /// </summary>
    Task<IReadOnlyList<TenantPlanPrice>> GetPricesForSnapshotAsync(
        Guid planId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a plan by its stable name within a tenant (used by self-service subscription flow).
    /// </summary>
    Task<TenantPlan?> GetByNameAndTenantAsync(
        string name,
        Guid tenantId,
        CancellationToken ct = default
    );
}
