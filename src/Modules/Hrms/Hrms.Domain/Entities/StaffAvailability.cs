using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Recurring weekly availability window for a staff member, consumed by Scheduling
/// as an operational availability reference. Tenant-scoped. References StaffMember by ID.
/// </summary>
public class StaffAvailability : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string StaffMemberId { get; set; } = null!;

    /// <summary>0 = Sunday ... 6 = Saturday.</summary>
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; } = null!;
    public string EndTime { get; set; } = null!;
    public bool IsAvailable { get; set; }
}
