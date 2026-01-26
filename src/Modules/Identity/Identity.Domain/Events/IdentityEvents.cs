using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new admin is created
/// </summary>
public sealed record AdminCreatedEvent(
    Guid AdminId,
    string Username,
    string? Email
) : DomainEvent;

/// <summary>
/// Event raised when an admin's role is assigned
/// </summary>
public sealed record AdminRoleAssignedEvent(
    Guid AdminId,
    Guid RoleId,
    Guid? SiteId
) : DomainEvent;

/// <summary>
/// Event raised when a new user registers
/// </summary>
public sealed record UserRegisteredEvent(
    Guid UserId,
    string Username,
    string? Email
) : DomainEvent;

/// <summary>
/// Event raised when a new permission is created
/// </summary>
public sealed record PermissionCreatedEvent(
    Guid PermissionId,
    string Resource,
    string Action
) : DomainEvent;

/// <summary>
/// Event raised when a new role is created
/// </summary>
public sealed record RoleCreatedEvent(
    Guid RoleId,
    string Code,
    Guid? SiteId
) : DomainEvent;

/// <summary>
/// Event raised when a new site is created
/// </summary>
public sealed record SiteCreatedEvent(
    Guid SiteId,
    string Code,
    Guid? ParentSiteId
) : DomainEvent;
