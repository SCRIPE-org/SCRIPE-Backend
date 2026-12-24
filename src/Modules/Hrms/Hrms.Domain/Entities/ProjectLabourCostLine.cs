using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Individual employee-to-project labour cost allocation line (null ProjectId denotes unallocated cost).
/// </summary>
public class ProjectLabourCostLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid BatchId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid PayrollEmployeeResultId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? ConstructionSiteId { get; set; }
    public LabourAllocationBasis AllocationBasis { get; set; } = LabourAllocationBasis.Unallocated;
    public decimal AllocationRatio { get; set; }
    public decimal WorkDaysOrUnits { get; set; }

    [AuditRedacted]
    public decimal GrossWageAmount { get; set; }

    [AuditRedacted]
    public decimal EmployerSocialInsuranceAmount { get; set; }

    [AuditRedacted]
    public decimal TotalAllocatedAmount { get; set; }

    public virtual ProjectLabourCostBatch Batch { get; set; } = default!;
    public virtual PayrollEmployeeResult PayrollEmployeeResult { get; set; } = default!;
    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual HrmsProject? Project { get; set; }
    public virtual ConstructionSite? ConstructionSite { get; set; }
}
