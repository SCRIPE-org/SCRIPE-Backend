using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Calculated earnings and withholding snapshot for an individual employee within a payroll run.
/// </summary>
public class PayrollEmployeeResult : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Reference to the parent PayrollRun.</summary>
    public Guid PayrollRunId { get; set; }

    /// <summary>Reference to the StaffMember.</summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>The remuneration basis used (Monthly, Daily, Hourly).</summary>
    public WageBasis WageBasis { get; set; } = WageBasis.Monthly;

    /// <summary>Base rate as of the payroll period.</summary>
    [AuditRedacted]
    public decimal BaseRate { get; set; }

    /// <summary>Computed base earnings (pro-rated or attendance-multiplied).</summary>
    [AuditRedacted]
    public decimal BaseEarnings { get; set; }

    /// <summary>Total approved monthly recurring allowances, bonuses, and commissions.</summary>
    [AuditRedacted]
    public decimal RecurringAllowances { get; set; }

    /// <summary>Total approved one-time earnings occurring within the period.</summary>
    [AuditRedacted]
    public decimal OneOffEarnings { get; set; }

    /// <summary>Total approved overtime compensation.</summary>
    [AuditRedacted]
    public decimal ApprovedOvertimeEarnings { get; set; }

    /// <summary>Total candidate deductions recorded (pending statutory/legal withholding approval).</summary>
    [AuditRedacted]
    public decimal RecordedDeductions { get; set; }

    /// <summary>Gross earnings = BaseEarnings + RecurringAllowances + OneOffEarnings + ApprovedOvertimeEarnings.</summary>
    [AuditRedacted]
    public decimal GrossEarnings { get; set; }

    /// <summary>Employee statutory withholdings (income tax + social insurance; 0 in Sprint 01).</summary>
    [AuditRedacted]
    public decimal EmployeeStatutoryWithholdings { get; set; }

    /// <summary>Employer statutory social insurance contributions (0 in Sprint 01; not subtracted from net).</summary>
    [AuditRedacted]
    public decimal EmployerStatutoryContributions { get; set; }

    // Scalar statutory snapshot fields for ETA / NOSI compliance reporting & reconciliation
    [AuditRedacted]
    public decimal InsurableWage { get; set; }

    [AuditRedacted]
    public decimal AnnualTaxableIncome { get; set; }

    [AuditRedacted]
    public decimal EmployeeSocialInsuranceAmount { get; set; }

    [AuditRedacted]
    public decimal EmployerSocialInsuranceAmount { get; set; }

    [AuditRedacted]
    public decimal IncomeTaxWithholdingAmount { get; set; }

    [AuditRedacted]
    public decimal MartyrsFundAmount { get; set; }

    /// <summary>Final net payable amount.</summary>
    [AuditRedacted]
    public decimal NetPayable { get; set; }

    /// <summary>Indicates if an input ambiguity or missing statutory parameter requires HR review.</summary>
    public bool RequiresReview { get; set; }

    /// <summary>Reason explaining why review is required.</summary>
    public string? ReviewReason { get; set; }

    // Navigation properties
    public virtual PayrollRun? PayrollRun { get; set; }
    public virtual StaffMember? StaffMember { get; set; }
    public virtual ICollection<PayrollLineItem> LineItems { get; set; } =
        new List<PayrollLineItem>();
}
