using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an admin's role is assigned.
/// </summary>
/// <param name="AdminId">The identifier of the admin receiving the role.</param>
/// <param name="RoleId">The identifier of the assigned role.</param>
/// <param name="TenantId">The optional tenant context for the role assignment.</param>
public sealed record AdminRoleAssignedEvent(Guid AdminId, Guid RoleId, Guid? TenantId)
    : DomainEvent;
