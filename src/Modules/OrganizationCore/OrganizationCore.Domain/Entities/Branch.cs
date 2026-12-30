using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace OrganizationCore.Domain.Entities;

/// <summary>
/// Branch entity
/// </summary>
/// <remarks>
/// Promoted from <c>AuditableEntity&lt;Guid&gt;</c> to <c>AggregateRoot&lt;Guid&gt;</c> so it can raise
/// <c>EntityDeletedEvent</c> on delete — see <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c>
/// derives from <c>AuditableEntity</c>, so this is additive; it requires
/// <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration, matching
/// <c>PersonProfileConfiguration</c>.
/// </remarks>
/// <summary>
/// Represents the Branch type.
/// </summary>
public class Branch : AggregateRoot<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>
    /// Versioned, name-only search projection maintained by OrganizationCore. Null until the
    /// operator backfill reaches pre-existing rows; never use this value for identity comparison.
    /// </summary>
    public string? NormalizedSearchName { get; set; }
    public int? SearchProfileVersion { get; set; }
    public Guid BusinessUnitId { get; set; }
    public virtual BusinessUnit BusinessUnitNavigation { get; set; } = null!;
    public string? TimeZone { get; set; }

    /// <summary>
    /// Records that this branch is being deleted, so modules holding a cross-module pointer at it —
    /// today only CustomFields, for <c>EntityReference</c> values — can clear that pointer. Call
    /// IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Contacts.Domain.Entities.ContactPerson.RaiseDeletedEvent</c> for the ordering rationale.
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent(
                "organization.branch",
                Id,
                TenantId,
                wasSoftDeleted
            )
        );
}
