using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Tenant-specific enablement of a canonical sport in the Academy module.
/// References a canonical sport in SportsCore without duplicating its taxonomy.
/// </summary>
public sealed class AcademyTenantSport : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// ID of the canonical sport in SportsCore.
    /// </summary>
    public Guid SportId { get; set; }

    /// <summary>
    /// When this sport was enabled for the tenant.
    /// </summary>
    public DateTime EnabledAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this sport was disabled for the tenant, if applicable.
    /// </summary>
    public DateTime? DisabledAt { get; set; }
}
