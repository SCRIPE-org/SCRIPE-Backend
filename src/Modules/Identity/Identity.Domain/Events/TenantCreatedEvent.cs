using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new tenant is created.
/// </summary>
/// <param name="TenantId">The unique identifier of the created tenant.</param>
/// <param name="Code">The unique code of the created tenant.</param>
/// <param name="ParentTenantId">The optional parent tenant identifier in the hierarchy.</param>
public sealed record TenantCreatedEvent(Guid TenantId, string Code, Guid? ParentTenantId)
    : DomainEvent;
