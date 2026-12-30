using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
/// Team entity
/// </summary>
/// <remarks>
/// Promoted from <c>AuditableEntity&lt;Guid&gt;</c> to <c>AggregateRoot&lt;Guid&gt;</c> so it can raise
/// <c>EntityDeletedEvent</c> on delete — see <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c>
/// derives from <c>AuditableEntity</c>, so this is additive; it requires
/// <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration, matching
/// <c>PersonProfileConfiguration</c>.
/// </remarks>
/// <summary>
/// Represents the Team type.
/// </summary>
public class Team : AggregateRoot<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = null!;
    public Guid DepartmentId { get; set; }
    public virtual Department DepartmentNavigation { get; set; } = null!;

    /// <summary>
    /// Records that this team is being deleted, so modules holding a cross-module pointer at it —
    /// today only CustomFields, for <c>EntityReference</c> values — can clear that pointer. Call
    /// IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Contacts.Domain.Entities.ContactPerson.RaiseDeletedEvent</c> for the ordering rationale.
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent(
                "organization.team",
                Id,
                TenantId,
                wasSoftDeleted
            )
        );
}
