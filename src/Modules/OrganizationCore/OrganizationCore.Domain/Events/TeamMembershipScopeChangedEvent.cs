using Core.Domain.Events;

namespace OrganizationCore.Domain.Events;

/// <summary>
/// Durable domain event raised when a <see cref="Entities.TeamMembership"/> changes effective scope
/// (assignment, role-lead update, or revocation) so outbox replay can reconcile operational-scope
/// cache stamps without re-applying the command.
/// </summary>
public sealed record TeamMembershipScopeChangedEvent(
    Guid MembershipId,
    Guid TenantId,
    Guid TeamId,
    Guid AdminId,
    bool IsRevoked
) : DomainEvent;
