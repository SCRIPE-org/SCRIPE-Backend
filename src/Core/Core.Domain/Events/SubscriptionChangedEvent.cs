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
    Dictionary<string, string> EffectiveFeatures
) : DomainEvent;
