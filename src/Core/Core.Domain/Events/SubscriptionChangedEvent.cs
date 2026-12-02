using Core.Domain.Events;

namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's subscription plan is created, changed, or revoked.
/// Carries subscription status so handlers can decide whether to grant or revoke permissions.
/// </summary>
public sealed record SubscriptionChangedEvent(
    Guid TenantId,
    Guid? EditionId,
    string? EditionName,
    DateTime? EndDate,
    Dictionary<string, string> EffectiveFeatures,
    /// <summary>Status of the subscription (Active, Canceled, PendingPayment, etc.).</summary>
    string SubscriptionStatus = "Active",
    Guid AssignedByAdminId = default,
    List<BundleExpansionDto>? BundleExpansions = null
) : DomainEvent
{
    /// <summary>
    /// True when this event represents a revocation (e.g., canceled, expired) — handler should
    /// remove permissions rather than grant them.
    /// </summary>
    public bool IsRevocation =>
        SubscriptionStatus
            is "Canceled"
                or "Expired"
                or "PendingPayment"
                or "Suspended"
                or "Revoked";
};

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
