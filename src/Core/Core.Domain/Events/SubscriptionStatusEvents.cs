namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's subscription is suspended.
/// Identity module should deactivate all tenant admins.
/// </summary>
public sealed record SubscriptionSuspendedEvent(Guid TenantId, string? Reason) : DomainEvent;

/// <summary>
/// Domain event published when a tenant's subscription is canceled.
/// Identity module should deactivate all tenant admins and clear permissions.
/// </summary>
public sealed record SubscriptionCanceledEvent(Guid TenantId, string? Reason) : DomainEvent;
