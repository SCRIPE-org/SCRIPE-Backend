using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Individual line-item component explaining an employee's gross earnings or deductions in a payroll calculation.
/// </summary>
public class PayrollLineItem : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Reference to the parent PayrollEmployeeResult.</summary>
    public Guid PayrollEmployeeResultId { get; set; }

    /// <summary>Classification of this line item.</summary>
    public PayrollLineType LineType { get; set; }

    /// <summary>Optional logical reference to the upstream HRMS entity (e.g. CompensationComponentId).</summary>
    public Guid? SourceEntityId { get; set; }

    /// <summary>Human-readable label for this line item.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Monetary amount for this line item.</summary>
    [AuditRedacted]
    public decimal Amount { get; set; }

    /// <summary>Mathematical or operational details explaining how this line was calculated.</summary>
    public string? CalculationDetails { get; set; }

    /// <summary>Indicates whether this specific line item is pending review.</summary>
    public bool IsPendingReview { get; set; }

    // Navigation property
    public virtual PayrollEmployeeResult? PayrollEmployeeResult { get; set; }
}

