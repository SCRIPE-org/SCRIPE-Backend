using Core.Domain.Events;

namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's subscription plan is created, changed, or revoked.
/// </summary>
public sealed record SubscriptionChangedEvent(
    Guid TenantId,
    Guid? EditionId,
    string? EditionName,
    DateTime? EndDate,
    Dictionary<string, string> EffectiveFeatures,
    Guid AssignedByAdminId = default,
    List<BundleExpansionDto>? BundleExpansions = null
) : DomainEvent;

/// <summary>
/// Pre-expanded bundle data carried by <see cref="SubscriptionChangedEvent"/>.
/// The Entitlements module resolves Bundles → permission codes + feature values
/// and passes them to Identity for materialization.
/// </summary>
public sealed record BundleExpansionDto(
    string BundleName,
    List<string> GrantPermissionCodes,
    List<string> DenyPermissionCodes,
    Dictionary<string, string> FeatureOverrides
);
