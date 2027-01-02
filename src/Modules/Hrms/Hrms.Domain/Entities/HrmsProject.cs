using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Contracting project entity owned by HRMS, linked logically to OrganizationCore Branch/Department.
/// </summary>
public class HrmsProject : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? NameAr { get; set; }
    public string? Description { get; set; }
    public string? ClientName { get; set; }
    public string? ContractReference { get; set; }
    public HrmsProjectStatus Status { get; set; } = HrmsProjectStatus.Planned;
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? ProjectManagerStaffId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
    public DateOnly? ActualEndDate { get; set; }

    [AuditRedacted]
    public decimal? BudgetAmount { get; set; }
    public string Currency { get; set; } = "EGP";

    public virtual StaffMember? ProjectManager { get; set; }
    public virtual ICollection<ConstructionSite> Sites { get; set; } = new List<ConstructionSite>();
    public virtual ICollection<ProjectStaffAssignment> Assignments { get; set; } =
        new List<ProjectStaffAssignment>();
}
