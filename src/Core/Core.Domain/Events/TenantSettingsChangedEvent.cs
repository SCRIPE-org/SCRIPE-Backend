namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's settings (quotas, security policies, branding)
/// are modified. The Entitlements module can subscribe to this event to detect
/// quota changes that may need reconciliation.
/// </summary>
public sealed record TenantSettingsChangedEvent(Guid TenantId, Guid ChangedByAdminId) : DomainEvent;
