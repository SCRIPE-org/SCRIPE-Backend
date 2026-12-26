using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// ContactRelationship entity
/// </summary>
public class ContactRelationship : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid SourceContactId { get; set; }
    public virtual Contact SourceContactNavigation { get; set; } = null!;
    public Guid TargetContactId { get; set; }
    public virtual Contact TargetContactNavigation { get; set; } = null!;
    public ContactRelationshipType RelationshipType { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}
