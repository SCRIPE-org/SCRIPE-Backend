using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// ContactRole entity
/// </summary>
public class ContactRole : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid ContactId { get; set; }
    public virtual Contact ContactNavigation { get; set; } = null!;
    public ContactRoleType RoleType { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}
