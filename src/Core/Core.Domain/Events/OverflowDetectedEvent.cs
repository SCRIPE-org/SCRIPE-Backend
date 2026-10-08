namespace Core.Domain.Events;

/// <summary>
/// Published after a subscription downgrade (trial expiry or suspension) when
/// the tenant's current resource counts exceed the fallback edition's limits.
///
/// Consumers can use this to:
/// - Block creation of new resources (enforced via quota checks)
/// - Log an audit warning
/// - Notify tenant administrators about the overflow
/// </summary>
public sealed record OverflowDetectedEvent(
    /// <summary>The tenant affected.</summary>
    Guid TenantId,
    /// <summary>The new (downgraded) edition the tenant is now on.</summary>
    Guid NewEditionId,
    /// <summary>Name of the new edition.</summary>
    string? NewEditionName,
    /// <summary>List of resources that exceed the new edition's limits.</summary>
    IReadOnlyList<OverflowItem> Overflows
) : DomainEvent;

/// <summary>A single resource that exceeds its edition limit after downgrade.</summary>
/// <summary>
/// Represents the OverflowItem type.
/// </summary>
public sealed record OverflowItem(
    /// <summary>Feature code, e.g. "Identity.Admins.MaxPerTenant".</summary>
    string FeatureCode,
    /// <summary>The limit imposed by the new edition (-1 = unlimited).</summary>
    int Limit,
    /// <summary>Current count of this resource.</summary>
    int CurrentCount,
    /// <summary>How many resources are over the limit.</summary>
    int OverflowAmount
);
