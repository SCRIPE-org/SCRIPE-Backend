namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's subscription is suspended.
/// Identity module should deactivate all tenant admins.
/// </summary>
public sealed record SubscriptionSuspendedEvent(Guid TenantId, string? Reason) : DomainEvent;

/// <summary>
/// Domain event published when a tenant's subscription is resumed from suspension.
/// Identity module should reactivate all tenant admins and clear tenant suspension.
/// </summary>
public sealed record SubscriptionResumedEvent(Guid TenantId) : DomainEvent;

/// <summary>
/// Domain event published when a tenant's subscription is canceled.
/// Identity module should deactivate all tenant admins and clear permissions.
/// </summary>
public sealed record SubscriptionCanceledEvent(Guid TenantId, string? Reason) : DomainEvent;
