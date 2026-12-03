using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Classification of employment contract duration and nature.
/// </summary>
public enum EmploymentContractType
{
    FixedTerm = 1,
    IndefiniteTerm = 2,
    Temporary = 3,
    Probationary = 4,
    Consultancy = 5,
    Internship = 6,
}

/// <summary>
/// Status of an employment contract record.
/// </summary>
public enum EmploymentContractStatus
{
    Draft = 0,
    Active = 1,
    Renewed = 2,
    Terminated = 3,
    Expired = 4,
}

/// <summary>
/// Employment contract record for a staff member.
/// Captures formal agreed terms, dates, historical renewals/amendments, and signed media attachment.
/// </summary>
public class EmploymentContract : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Logical ID of the staff member (StaffMember.Id).</summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>Human-readable or reference contract number per tenant (e.g. CNT-2026-0001).</summary>
    public string ContractNumber { get; set; } = string.Empty;

    public EmploymentContractType ContractType { get; set; } = EmploymentContractType.FixedTerm;
    public EmploymentContractStatus Status { get; set; } = EmploymentContractStatus.Active;

    public DateTime StartDate { get; set; }

    /// <summary>Null for indefinite-term contracts.</summary>
    public DateTime? EndDate { get; set; }
    public DateTime? SignedDate { get; set; }

    public string? JobTitle { get; set; }
    public Guid? JobGradeId { get; set; }
    public string? LegalEmployerName { get; set; }

    public decimal? WorkingHoursPerWeek { get; set; }
    public int? NoticePeriodDays { get; set; }

    /// <summary>Confidential agreement compensation term.</summary>
    [AuditRedacted]
    public decimal? BaseSalary { get; set; }
    public string? Currency { get; set; } = "EGP";

    /// <summary>Secure attachment reference in Media service.</summary>
    public Guid? DocumentMediaId { get; set; }
    public string? DocumentFileName { get; set; }

    public string? Notes { get; set; }

    /// <summary>Links to the prior contract when this record represents an amendment or renewal.</summary>
    public Guid? PreviousContractId { get; set; }
    public string? AmendmentReason { get; set; }

    /// <summary>Indicates whether this contract is currently active for the staff member.</summary>
    public bool IsActive { get; set; } = true;
}
