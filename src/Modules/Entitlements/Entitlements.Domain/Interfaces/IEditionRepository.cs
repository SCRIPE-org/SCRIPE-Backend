using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Edition repository interface.
/// </summary>
public interface IEditionRepository : IRepository<Edition, Guid>
{
    /// <summary>Get paginated list of editions with optional search and tenant scoping.</summary>
    Task<(IReadOnlyList<Edition> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool includeRetired = false,
        Guid? visibleToTenantId = null,
        bool excludeSystemEditions = false,
        CancellationToken ct = default
    );

    /// <summary>Check if an edition with the given name already exists.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Get an edition with all its EditionFeature rows eagerly loaded.</summary>
    Task<Edition?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get an edition with all its EditionFeature rows eagerly loaded and tracked for updates.</summary>
    Task<Edition?> GetWithFeaturesTrackedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get an edition with features AND versions, tracked for updates.</summary>
    Task<Edition?> GetWithFeaturesAndVersionsTrackedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Atomically upsert a feature value for an edition, with optional display label and highlight overrides.</summary>
    Task UpsertFeatureValueAsync(
        Guid editionId,
        Guid featureId,
        string value,
        string? displayLabelEn = null,
        string? displayLabelAr = null,
        bool? isHighlight = null,
        int? highlightOrder = null,
        CancellationToken ct = default
    );

    /// <summary>Get editions created by a specific tenant (retailer editions).</summary>
    Task<IReadOnlyList<Edition>> GetByCreatorTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get editions that have pending/rolling versions (for rollout job).</summary>
    Task<IReadOnlyList<Edition>> GetEditionsWithPendingVersionsAsync(
        CancellationToken ct = default
    );

    /// <summary>Add a new EditionVersion directly (avoids AsNoTracking navigation issues).</summary>
    Task AddVersionAsync(EditionVersion version, CancellationToken ct = default);
}
