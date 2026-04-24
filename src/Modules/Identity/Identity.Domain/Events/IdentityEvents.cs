using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new admin is created
/// </summary>
public sealed record AdminCreatedEvent(Guid AdminId, string Username, string? Email) : DomainEvent;

/// <summary>
/// Event raised when an admin's role is assigned
/// </summary>
public sealed record AdminRoleAssignedEvent(Guid AdminId, Guid RoleId, Guid? TenantId)
    : DomainEvent;

/// <summary>
/// Event raised when an admin is added to a user group.
/// </summary>
public sealed record AdminUserGroupAssignedEvent(Guid AdminId, Guid UserGroupId) : DomainEvent;

/// <summary>
/// Event raised when a new user registers
/// </summary>
public sealed record UserRegisteredEvent(Guid UserId, string Username, string? Email) : DomainEvent;

/// <summary>
/// Event raised when a new permission is created
/// </summary>
public sealed record PermissionCreatedEvent(Guid PermissionId, string Resource, string Action)
    : DomainEvent;

/// <summary>
/// Event raised when a new role is created
/// </summary>
public sealed record RoleCreatedEvent(Guid RoleId, string Code, Guid? TenantId) : DomainEvent;

/// <summary>
/// Event raised when a new tenant is created
/// </summary>
public sealed record TenantCreatedEvent(Guid TenantId, string Code, Guid? ParentTenantId)
    : DomainEvent;
