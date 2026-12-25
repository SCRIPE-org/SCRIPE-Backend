using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// PersonProfile entity
/// </summary>
/// <remarks>
/// Extends <c>AggregateRoot&lt;Guid&gt;</c> so it can raise <c>EntityDeletedEvent</c> on delete — see
/// <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c> derives from <c>AuditableEntity</c>, so this
/// is additive; it requires <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration.
/// </remarks>
/// <summary>
/// Represents the PersonProfile type.
/// </summary>
public class PersonProfile : AggregateRoot<Guid>, ITenantAwareEntity
{
    private Guid? _tenantId;

    public Guid? TenantId
    {
        get => _tenantId;
        init => _tenantId = value;
    }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set
        {
            if (!_tenantId.HasValue)
            {
                _tenantId = value;
            }
        }
    }

    public Guid ContactId { get; init; }
    public virtual Contact ContactNavigation { get; set; } = null!;

    /// <summary>The exact full name entered by the user; not split or normalized.</summary>
    [AuditRedacted]
    public string? FullName { get; set; }

    [AuditRedacted]
    public string? GivenName { get; set; }

    [AuditRedacted]
    public string? MiddleNames { get; set; }

    [AuditRedacted]
    public string? FamilyName { get; set; }

    /// <summary>Legacy structured fields retained without backfill for compatibility.</summary>
    [AuditRedacted]
    public string? FirstName { get; set; }

    [AuditRedacted]
    public string? LastName { get; set; }

    [AuditRedacted]
    public DateTime? DateOfBirth { get; set; }

    [AuditRedacted]
    public bool IsMinor { get; set; }

    /// <summary>
    /// Records that this person is being deleted, so modules holding a cross-module reference pointer at
    /// it — such as CustomFields, for <c>EntityReference</c> values — can clear that pointer. Call
    /// IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Identity.Domain.Entities.CustomerAccount.RaiseDeletedEvent</c> for the ordering rationale.
    ///
    /// <para>
    /// <c>IsMinor</c> is why this one matters most for privacy rather than only correctness: a
    /// reference left pointing at a deleted youth record keeps that id reachable from another module's
    /// value row long after the record itself is gone.
    /// </para>
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(
            new Core.Domain.Events.EntityDeletedEvent("contacts.person", Id, TenantId, wasSoftDeleted)
        );
}
