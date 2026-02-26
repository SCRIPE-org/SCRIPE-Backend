using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Edition repository interface.
/// </summary>
public interface IEditionRepository : IRepository<Edition, Guid>
{
    /// <summary>Get paginated list of editions with optional search.</summary>
    Task<(IReadOnlyList<Edition> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool includeRetired = false,
        CancellationToken ct = default
    );

    /// <summary>Check if an edition with the given name already exists.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Get an edition with all its EditionFeature rows eagerly loaded.</summary>
    Task<Edition?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get an edition with all its EditionFeature rows eagerly loaded and tracked for updates.</summary>
    Task<Edition?> GetWithFeaturesTrackedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Atomically upsert a feature value for an edition.</summary>
    Task UpsertFeatureValueAsync(
        Guid editionId,
        Guid featureId,
        string value,
        CancellationToken ct = default
    );

    /// <summary>Get editions created by a specific tenant (retailer editions).</summary>
    Task<IReadOnlyList<Edition>> GetByCreatorTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get an edition with all its EditionBundle → Bundle → Rules eagerly loaded.
    /// Used for Bundle expansion during provisioning.
    /// </summary>
    Task<Edition?> GetWithBundlesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get an edition with Features AND Bundles (with their rules) eagerly loaded.
    /// Used by GetEditionByIdQuery for the detail page.
    /// </summary>
    Task<Edition?> GetWithFeaturesAndBundlesAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get an edition with Bundles tracked for mutation (soft delete).
    /// </summary>
    Task<Edition?> GetWithBundlesTrackedAsync(Guid id, CancellationToken ct = default);
}
