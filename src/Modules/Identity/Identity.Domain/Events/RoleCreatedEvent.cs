using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new role is created.
/// </summary>
/// <param name="RoleId">The unique identifier of the created role.</param>
/// <param name="Code">The unique code of the created role.</param>
/// <param name="TenantId">The optional owning tenant identifier, or null for system roles.</param>
public sealed record RoleCreatedEvent(Guid RoleId, string Code, Guid? TenantId) : DomainEvent;
