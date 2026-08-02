using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Wave 2A-02: Identity Context Extensions — domain events for tenant-context switching,
/// scoped access grants, and device registration.
/// </summary>

/// <summary>Event raised when an admin switches their active tenant drill-down context.</summary>
public sealed record TenantContextSwitchedEvent(Guid AdminId, Guid? PreviousTenantId, Guid? NewTenantId)
    : DomainEvent;

/// <summary>Event raised when an ad-hoc ScopeGrant is issued to an admin.</summary>
public sealed record ScopedAccessGrantedEvent(
    Guid AdminId,
    Guid PermissionId,
    string Scope,
    Guid GrantedByAdminId,
    DateTime? ExpiresAt
) : DomainEvent;

/// <summary>Event raised when an active ScopeGrant is revoked.</summary>
public sealed record ScopedAccessRevokedEvent(Guid AdminId, Guid PermissionId, Guid RevokedByAdminId)
    : DomainEvent;

/// <summary>Event raised when a device registration is revoked (signed out remotely).</summary>
public sealed record DeviceRevokedEvent(Guid DeviceRegistrationId, Guid? AdminId, Guid? UserId)
    : DomainEvent;
