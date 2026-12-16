using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using OrganizationCore.Domain.Events;

namespace OrganizationCore.Domain.Entities;

/// <summary>
/// Authoritative membership linking an Identity administrator (and optionally an HRMS staff profile)
/// to an organizational <see cref="Team"/>, with explicit lead designation and temporal validity.
/// Replaces unverified caller-supplied team IDs across authorization policies (Option D Track 1).
/// </summary>
public class TeamMembership : AggregateRoot<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier (strictly tenant-isolated).</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Identifier of the <see cref="Team"/> within the same tenant.</summary>
    public Guid TeamId { get; set; }

    /// <summary>Logical identifier of the Identity administrator (no cross-module FK).</summary>
    public Guid AdminId { get; set; }

    /// <summary>Optional logical identifier of the linked HRMS staff profile.</summary>
    public Guid? StaffMemberId { get; set; }

    /// <summary>Whether this member leads the team (grants <c>managed_teams</c> scope when permitted).</summary>
    public bool IsLead { get; set; }

    /// <summary>UTC timestamp when the membership becomes active.</summary>
    public DateTime ValidFromUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Optional UTC timestamp when the membership expires automatically.</summary>
    public DateTime? ValidToUtc { get; set; }

    /// <summary>UTC timestamp when the membership was explicitly revoked, if revoked.</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Navigation to the owning team.</summary>
    public virtual Team TeamNavigation { get; set; } = null!;

    /// <summary>
    /// Enqueues a durable outbox event recording a persisted membership scope change before SaveChangesAsync.
    /// </summary>
    public void RaiseScopeChangedEvent(bool isRevoked) =>
        AddDomainEvent(
            new TeamMembershipScopeChangedEvent(
                MembershipId: Id,
                TenantId: TenantId ?? Guid.Empty,
                TeamId: TeamId,
                AdminId: AdminId,
                IsRevoked: isRevoked
            )
        );
}
