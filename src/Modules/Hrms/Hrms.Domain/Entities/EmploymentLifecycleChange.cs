using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Purpose-built immutable audit record of a dated employment change or transition.
/// Tenant-scoped. References StaffMember by logical ID.
/// </summary>
public class EmploymentLifecycleChange : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Logical reference to the target StaffMember.
    /// </summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>
    /// The category of lifecycle change: Hire, Transfer, Promotion, JobChange, GradeChange, ManagerChange, ProbationEvaluation, Termination.
    /// </summary>
    public string ChangeType { get; set; } = null!;

    /// <summary>
    /// The effective date of the lifecycle event.
    /// </summary>
    public DateTime EffectiveDate { get; set; }

    /// <summary>
    /// Structured or freeform reason for the change.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Contextual notes or administrative remarks.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Human-readable snapshot of affected values prior to change.
    /// </summary>
    public string? PreviousSummary { get; set; }

    /// <summary>
    /// Human-readable snapshot of new values following change.
    /// </summary>
    public string? NewSummary { get; set; }

    public Guid? PreviousHomeBranchId { get; set; }
    public Guid? NewHomeBranchId { get; set; }

    public Guid? PreviousPrimaryDepartmentId { get; set; }
    public Guid? NewPrimaryDepartmentId { get; set; }

    public Guid? PreviousJobDefinitionId { get; set; }
    public Guid? NewJobDefinitionId { get; set; }

    public Guid? PreviousJobGradeId { get; set; }
    public Guid? NewJobGradeId { get; set; }

    public Guid? PreviousDirectManagerId { get; set; }
    public Guid? NewDirectManagerId { get; set; }

    public DateTime? PreviousEndDate { get; set; }
    public DateTime? NewEndDate { get; set; }
}
