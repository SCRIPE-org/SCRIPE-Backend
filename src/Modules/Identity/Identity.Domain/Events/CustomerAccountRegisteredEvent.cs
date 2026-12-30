using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a new customer account registers.
/// </summary>
/// <param name="CustomerAccountId">The unique identifier of the registered customer account.</param>
/// <param name="Username">The username of the registered customer account.</param>
/// <param name="Email">The optional email address of the registered customer account.</param>
public sealed record CustomerAccountRegisteredEvent(
    Guid CustomerAccountId,
    string Username,
    string? Email
) : DomainEvent;
