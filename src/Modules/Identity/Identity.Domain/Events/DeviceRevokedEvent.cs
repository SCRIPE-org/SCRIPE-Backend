using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a device registration is revoked (signed out remotely).
/// </summary>
/// <param name="DeviceRegistrationId">The identifier of the revoked device registration.</param>
/// <param name="AdminId">The associated admin identifier, if the device belonged to an admin.</param>
/// <param name="UserId">The associated user identifier, if the device belonged to an end user.</param>
public sealed record DeviceRevokedEvent(Guid DeviceRegistrationId, Guid? AdminId, Guid? UserId)
    : DomainEvent;
