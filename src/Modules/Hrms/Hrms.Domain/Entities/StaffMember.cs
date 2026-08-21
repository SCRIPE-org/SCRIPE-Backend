using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Staff business profile. Owned by HRMS, tenant-scoped. Links to an Identity
/// actor by stable ID only (no cross-module FK/navigation).
/// </summary>
/// <remarks>
/// Wave 4 row 4.5 promoted this from <c>AuditableEntity&lt;Guid&gt;</c> to
/// <c>AggregateRoot&lt;Guid&gt;</c> so it can raise <c>EntityDeletedEvent</c> on delete — see
/// <see cref="RaiseDeletedEvent"/>. <c>AggregateRoot</c> derives from <c>AuditableEntity</c>, so this
/// adds a domain-event list and takes nothing away; the only accompanying requirement is
/// <c>builder.Ignore(e =&gt; e.DomainEvents)</c> in the EF configuration, matching what
/// <c>UserConfiguration</c> and <c>AdminConfiguration</c> already do for the two types that were
/// aggregate roots before this.
/// </remarks>
public class StaffMember : AggregateRoot<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Optional stable link to an Identity Admin or User aggregate; null until access is
    /// needed. Identity is a different module, so this is a plain Guid reference only --
    /// never an EF navigation/FK (rule 9). Validated tenant-scoped via IAdminReader/
    /// IUserReader before persistence (F-18 fold-in; see PartyKernel's LinkedAdminId/
    /// LinkedUserId under F-18b for the identical pattern).
    /// </summary>
    public Guid? IdentityUserId { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string? Email { get; set; }
    public string? JobTitle { get; set; }
    public new bool IsActive { get; set; }

    /// <summary>
    /// Wave 4. Records that this staff member is being deleted, so modules holding a cross-module
    /// pointer at it — today only CustomFields, for <c>EntityReference</c> values — can clear that
    /// pointer. Call IMMEDIATELY BEFORE the repository delete, in the same unit of work; see
    /// <c>Identity.Domain.Entities.User.RaiseDeletedEvent</c> for why that ordering is what makes the
    /// event atomic with the delete, and why the entity-type key lives on the entity.
    ///
    /// <para>
    /// This type is the primary <c>EntityReference</c> target in the Wave 4 design, so it is the one
    /// whose references dangle first if this is not called. The key literal must stay identical to the
    /// one registered in <c>Core.Application.CoreEntityTypeCatalog</c>; a test asserts they agree.
    /// </para>
    /// </summary>
    public void RaiseDeletedEvent(bool wasSoftDeleted = true) =>
        AddDomainEvent(new Core.Domain.Events.EntityDeletedEvent(
            "hrms.staff-member", Id, TenantId, wasSoftDeleted));
}
