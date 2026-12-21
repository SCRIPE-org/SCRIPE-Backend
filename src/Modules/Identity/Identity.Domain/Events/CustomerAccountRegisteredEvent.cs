using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new user registers.
/// </summary>
/// <param name="UserId">The unique identifier of the registered user.</param>
/// <param name="Username">The username of the registered user.</param>
/// <param name="Email">The optional email address of the registered user.</param>
public sealed record CustomerAccountRegisteredEvent(Guid UserId, string Username, string? Email)
    : DomainEvent;
