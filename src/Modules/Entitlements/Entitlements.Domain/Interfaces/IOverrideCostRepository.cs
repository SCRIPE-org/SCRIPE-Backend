namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for override cost adjustments (1:1 with TenantFeatureOverride).
/// </summary>
public interface IOverrideCostRepository
{
    /// <summary>Get cost adjustment for a specific override.</summary>
    Task<Entities.OverrideCostAdjustment?> GetByOverrideIdAsync(
        Guid overrideId,
        CancellationToken ct = default
    );

    /// <summary>Get all cost adjustments for a tenant (across all their overrides).</summary>
    Task<List<Entities.OverrideCostAdjustment>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Create or update a cost adjustment.</summary>
    Task UpsertAsync(Entities.OverrideCostAdjustment adjustment, CancellationToken ct = default);

    /// <summary>Delete a cost adjustment by override ID.</summary>
    Task DeleteAsync(Guid overrideId, CancellationToken ct = default);
}
