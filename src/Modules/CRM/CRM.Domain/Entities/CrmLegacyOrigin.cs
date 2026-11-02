using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Origin provenance record tracking entities migrated from legacy Platform Sales schema.
/// Preserves legacy primary keys and lineage across database migrations.
/// </summary>
public class CrmLegacyOrigin : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant data isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Name of the originating database table in the legacy system.
    /// </summary>
    public string LegacyTable { get; set; } = null!;

    /// <summary>
    /// String representation of the legacy entity's primary key identifier.
    /// </summary>
    public string LegacyId { get; set; } = null!;

    /// <summary>
    /// CRM entity classification (e.g. "crm.lead", "crm.account", "crm.opportunity").
    /// </summary>
    public string CrmEntityType { get; set; } = null!;

    /// <summary>
    /// Newly allocated GUID identifier in the SCRIPE CRM schema.
    /// </summary>
    public Guid CrmEntityId { get; set; }

    /// <summary>
    /// UTC timestamp recording when this record was migrated into SCRIPE CRM.
    /// </summary>
    public DateTime MigratedAtUtc { get; set; }
}
