using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Tenant-owned leave type catalog item (e.g. Annual, Casual, Sick, Maternity, Unpaid).
/// Defines charging behavior, attachment requirements, and statutory constraints.
/// </summary>
public class LeaveType : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;

    /// <summary>
    /// Unique uppercase code within tenant (e.g. ANNUAL, CASUAL, SICK).
    /// </summary>
    public string Code { get; set; } = string.Empty;

    public LeaveCategory Category { get; set; } = LeaveCategory.Annual;

    /// <summary>
    /// If true, approved leave of this type deducts from the employee's Annual Leave balance.
    /// In Egypt, Casual Leave (Art. 128) draws directly from the Annual Leave balance.
    /// Sick, Maternity, Unpaid, and Study leaves must NOT deduct from Annual Leave.
    /// </summary>
    public bool DeductsFromAnnualBalance { get; set; } = true;

    /// <summary>
    /// Maximum consecutive working days permitted for a single request (e.g. 2 for Casual).
    /// </summary>
    public int? MaxConsecutiveDays { get; set; }

    /// <summary>
    /// Maximum total days allowed per leave year (e.g. 7 for Casual).
    /// </summary>
    public int? MaxDaysPerYear { get; set; }

    /// <summary>
    /// If true, evidence or supporting document (medical certificate, etc.) is mandatory.
    /// </summary>
    public bool RequiresAttachment { get; set; }

    public bool IsPaid { get; set; } = true;

    public new bool IsActive { get; set; } = true;

    public string? Description { get; set; }
}
