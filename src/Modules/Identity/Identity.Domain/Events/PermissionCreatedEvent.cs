using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new permission is created.
/// </summary>
/// <param name="PermissionId">The unique identifier of the created permission.</param>
/// <param name="Resource">The resource key governed by the permission.</param>
/// <param name="Action">The action key governed by the permission.</param>
public sealed record PermissionCreatedEvent(Guid PermissionId, string Resource, string Action)
    : DomainEvent;
