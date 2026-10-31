using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Origin provenance record tracking entities migrated from legacy Platform Sales schema.
/// </summary>
public class CrmLegacyOrigin : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string LegacyTable { get; set; } = null!;
    public string LegacyId { get; set; } = null!;
    public string CrmEntityType { get; set; } = null!;
    public Guid CrmEntityId { get; set; }
    public DateTime MigratedAtUtc { get; set; }
}
