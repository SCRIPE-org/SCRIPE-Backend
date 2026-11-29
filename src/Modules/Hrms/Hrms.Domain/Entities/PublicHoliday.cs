using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Tenant-owned official public holiday date.
/// Used by schedule-aware counting to exclude statutory official holidays from chargeable leave days.
/// </summary>
public class PublicHoliday : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;

    /// <summary>
    /// Calendar business date of the official holiday.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Calendar year (e.g. 2026).
    /// </summary>
    public int Year { get; set; }

    /// <summary>
    /// Optional branch scope. If null, holiday applies platform-wide to all branches in tenant.
    /// </summary>
    public Guid? BranchId { get; set; }

    public new bool IsActive { get; set; } = true;
}
