using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// ContactPoint entity
/// </summary>
public class ContactPoint : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid ContactId { get; set; }
    public virtual Contact ContactNavigation { get; set; } = null!;
    public ContactPointType Type { get; set; }

    [AuditRedacted]
    public string Value { get; set; } = null!;
    public bool IsPrimary { get; set; }
}
