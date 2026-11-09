using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Identity context domain events for tenant-context switching,
/// scoped access grants, and device registration.
/// </summary>
/// <summary>Event raised when an admin switches their active tenant drill-down context.</summary>
/// <summary>
/// Represents the TenantContextSwitchedEvent type.
/// </summary>
public sealed record TenantContextSwitchedEvent(
    Guid AdminId,
    Guid? PreviousTenantId,
    Guid? NewTenantId
) : DomainEvent;

/// <summary>Event raised when an ad-hoc ScopeGrant is issued to an admin.</summary>
/// <summary>
/// Represents the ScopedAccessGrantedEvent type.
/// </summary>
public sealed record ScopedAccessGrantedEvent(
    Guid AdminId,
    Guid PermissionId,
    string Scope,
    Guid GrantedByAdminId,
    DateTime? ExpiresAt
) : DomainEvent;

/// <summary>Event raised when an active ScopeGrant is revoked.</summary>
/// <summary>
/// Represents the ScopedAccessRevokedEvent type.
/// </summary>
public sealed record ScopedAccessRevokedEvent(
    Guid AdminId,
    Guid PermissionId,
    Guid RevokedByAdminId
) : DomainEvent;

/// <summary>Event raised when a device registration is revoked (signed out remotely).</summary>
/// <summary>
/// Represents the DeviceRevokedEvent type.
/// </summary>
public sealed record DeviceRevokedEvent(Guid DeviceRegistrationId, Guid? AdminId, Guid? UserId)
    : DomainEvent;
