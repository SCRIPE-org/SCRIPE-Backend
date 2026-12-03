using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Operational remuneration adjustment or deduction line item.
/// Represents allowances, bonuses, commissions, or recorded administrative deductions.
/// </summary>
public class CompensationComponent : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Logical reference to StaffMember.Id.</summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>Component category: Allowance, Bonus, Commission, or Deduction.</summary>
    public CompensationComponentCategory Category { get; set; }

    /// <summary>Recurrence: MonthlyRecurring or OneTime.</summary>
    public CompensationComponentFrequency Frequency { get; set; } =
        CompensationComponentFrequency.MonthlyRecurring;

    /// <summary>Descriptive title or name of the component.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional short categorization or GL mapping code.</summary>
    public string? Code { get; set; }

    /// <summary>Confidential component monetary amount.</summary>
    [AuditRedacted]
    public decimal Amount { get; set; }

    /// <summary>Currency code (default: EGP).</summary>
    public string Currency { get; set; } = "EGP";

    /// <summary>Inclusive effective start date.</summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Optional inclusive effective end date. Required if OneTime.</summary>
    public DateOnly? EffectiveTo { get; set; }

    /// <summary>Informational flag indicating statutory tax treatment (for future payroll integration).</summary>
    public bool IsTaxable { get; set; }

    /// <summary>Informational flag indicating social insurance treatment.</summary>
    public bool IsSubjectToSocialInsurance { get; set; }

    /// <summary>Lifecycle status: Active, Inactive, Cancelled.</summary>
    public CompensationComponentStatus Status { get; set; } = CompensationComponentStatus.Active;

    /// <summary>Documented rationale if the component is cancelled.</summary>
    public string? CancellationReason { get; set; }

    /// <summary>Timestamp when cancellation occurred.</summary>
    public DateTime? CancelledAt { get; set; }

    /// <summary>Identifier of the administrative user who cancelled this component.</summary>
    public Guid? CancelledByUserId { get; set; }

    // Navigation property within HRMS
    public virtual StaffMember? StaffMember { get; set; }
}
