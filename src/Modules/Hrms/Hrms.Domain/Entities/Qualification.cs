using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Academic/professional qualification for a staff member. Tenant-scoped.
/// References StaffMember by ID.
/// </summary>
public class Qualification : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Institution { get; set; }
    public DateTime? AwardedOn { get; set; }
}
