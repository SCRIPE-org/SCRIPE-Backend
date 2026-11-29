using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// TenantFeatureOverride repository interface.
/// </summary>
public interface IFeatureOverrideRepository : IRepository<TenantFeatureOverride, Guid>
{
    /// <summary>Get all overrides for a specific tenant.</summary>
    Task<IReadOnlyList<TenantFeatureOverride>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get a specific override for a tenant + feature combination.</summary>
    /// <param name="includeDeleted">If true, also returns soft-deleted overrides (for upsert/undelete).</param>
    Task<TenantFeatureOverride?> GetByTenantAndFeatureAsync(
        Guid tenantId,
        Guid featureId,
        bool includeDeleted = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a tracked entity by ID, optionally including soft-deleted records.
    /// Used when you need to mutate a previously soft-deleted entity (undelete).
    /// </summary>
    Task<TenantFeatureOverride?> GetTrackedByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Soft-deletes ALL overrides (and their cost adjustments) for a tenant.
    /// Loads entities as TRACKED so IsDeleted mutation persists via SaveChanges.
    /// Returns the number of overrides that were soft-deleted.
    /// </summary>
    Task<int> SoftDeleteByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Soft-deletes overrides for a specific set of feature IDs for a tenant.
    /// GAP-M4: Used by ChangeEditionCommandHandler for selective cleanup —
    /// only removes overrides for features NOT in the new edition, preserving
    /// custom sales deals for features shared between old and new editions.
    /// Returns the number of overrides that were soft-deleted.
    /// </summary>
    Task<int> SoftDeleteByTenantAndFeaturesAsync(
        Guid tenantId,
        ISet<Guid> featureIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Un-deletes ALL soft-deleted overrides (and their cost adjustments) for a tenant.
    /// Used when resuming/restoring from a downgrade to recover override pricing.
    /// Returns the number of overrides that were restored.
    /// </summary>
    Task<int> UndeleteByTenantAsync(Guid tenantId, CancellationToken ct = default);
}
