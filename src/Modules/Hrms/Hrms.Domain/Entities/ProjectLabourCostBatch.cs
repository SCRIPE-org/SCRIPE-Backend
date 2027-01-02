using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Batch reconciling a finalized payroll run's total labour cost across contracting projects/sites.
/// </summary>
public class ProjectLabourCostBatch : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public LabourCostAllocationStatus Status { get; set; } = LabourCostAllocationStatus.Draft;

    [AuditRedacted]
    public decimal TotalPayrollCost { get; set; }

    [AuditRedacted]
    public decimal TotalAllocatedCost { get; set; }

    [AuditRedacted]
    public decimal TotalUnallocatedCost { get; set; }
    public string Currency { get; set; } = "EGP";
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? GeneratedBy { get; set; }
    public DateTimeOffset? FinalizedAtUtc { get; set; }
    public string? FinalizedBy { get; set; }

    public virtual PayrollRun PayrollRun { get; set; } = default!;
    public virtual PayrollPeriod PayrollPeriod { get; set; } = default!;
    public virtual ICollection<ProjectLabourCostLine> Lines { get; set; } =
        new List<ProjectLabourCostLine>();
}
