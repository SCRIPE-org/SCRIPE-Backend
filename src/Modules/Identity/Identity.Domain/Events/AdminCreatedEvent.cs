using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new admin is created.
/// </summary>
/// <param name="AdminId">The unique identifier of the created admin.</param>
/// <param name="Username">The username assigned to the admin.</param>
/// <param name="Email">The optional email address of the admin.</param>
public sealed record AdminCreatedEvent(Guid AdminId, string Username, string? Email) : DomainEvent;
