using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Certification held by a staff member. Tenant-scoped. References StaffMember by ID.
/// </summary>
public class Certification : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Issuer { get; set; }
    public DateTime IssuedOn { get; set; }

    /// <summary>Null when the certification does not expire.</summary>
    public DateTime? ExpiresOn { get; set; }
}
