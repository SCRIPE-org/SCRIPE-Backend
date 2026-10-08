using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
/// PartyPerson entity
/// </summary>
/// <remarks>
/// Extends <c>AggregateRoot&lt;Guid&gt;</c> so it can raise <c>EntityDeletedEvent</c> on delete â€” see
/// <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c> derives from <c>AuditableEntity</c>, so this
/// is additive; it requires <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration.
/// </remarks>
/// <summary>
/// Represents the PartyPerson type.
/// </summary>
public class PartyPerson : AggregateRoot<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid PartyId { get; set; }
    public virtual Party PartyNavigation { get; set; } = null!;
    public string FirstName { get; set; } =
    null!;
    public string LastName { get; set; } =
    null!;
    public DateTime? DateOfBirth { get; set; }
    public bool IsMinor { get; set; }

    /// <summary>
    /// Records that this person is being deleted, so modules holding a cross-module reference pointer at
    /// it â€” such as CustomFields, for <c>EntityReference</c> values â€” can clear that pointer. Call
    /// IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Identity.Domain.Entities.User.RaiseDeletedEvent</c> for the ordering rationale.
    ///
    /// <para>
    /// <c>IsMinor</c> is why this one matters most for privacy rather than only correctness: a
    /// reference left pointing at a deleted youth record keeps that id reachable from another module's
    /// value row long after the record itself is gone.
    /// </para>
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(new Core.Domain.Events.EntityDeletedEvent(
            "party.person", Id, TenantId, wasSoftDeleted));
}
