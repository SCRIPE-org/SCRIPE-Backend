namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's permissions are changed via BFS cascade
/// or direct permission sync. The Entitlements module can subscribe to this event
/// to trigger feature re-evaluation or audit logging.
/// </summary>
public sealed record TenantPermissionsChangedEvent(
    Guid TenantId,
    List<string> AddedPermissions,
    List<string> RemovedPermissions,
    Guid ChangedByAdminId
) : DomainEvent;
