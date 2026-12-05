using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Execution snapshot of a payroll run within a designated payroll period.
/// </summary>
public class PayrollRun : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Reference to the associated PayrollPeriod.</summary>
    public Guid PayrollPeriodId { get; set; }

    /// <summary>Human-readable run reference (e.g., "PR-2026-10-01").</summary>
    public string RunNumber { get; set; } = string.Empty;

    /// <summary>Date and time this payroll run was generated or executed.</summary>
    public DateTimeOffset RunDate { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Current lifecycle and review status.</summary>
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;

    /// <summary>Aggregated total gross earnings across all calculated employees.</summary>
    [AuditRedacted]
    public decimal TotalGrossEarnings { get; set; }

    /// <summary>Aggregated total net payable.</summary>
    [AuditRedacted]
    public decimal TotalNetPayable { get; set; }

    /// <summary>Total count of employees included in this payroll run.</summary>
    public int TotalEmployeesCount { get; set; }

    /// <summary>Count of employees requiring administrative or statutory review.</summary>
    public int NeedsReviewCount { get; set; }

    /// <summary>Optional operational or audit notes for this run.</summary>
    public new string? Notes { get; set; }

    /// <summary>Timestamp when this run was formally finalized and sealed.</summary>
    public DateTimeOffset? FinalizedAtUtc { get; set; }

    /// <summary>Identity or name of the authorized operator who finalized the run.</summary>
    public string? FinalizedBy { get; set; }

    /// <summary>Lifecycle tracking of payment distribution.</summary>
    public PayrollPaymentStatus PaymentStatus { get; set; } = PayrollPaymentStatus.NotReported;

    /// <summary>External payment batch or transfer reference recorded by operator.</summary>
    public string? PaymentReference { get; set; }

    /// <summary>Method used for disbursement (e.g. BankTransfer, Cash, Cheque).</summary>
    public string? PaymentMethod { get; set; }

    /// <summary>Timestamp when payment reference was recorded.</summary>
    public DateTimeOffset? PaymentReportedAtUtc { get; set; }

    /// <summary>Operator identity who reported the payment reference.</summary>
    public string? PaymentReportedBy { get; set; }

    // Navigation properties
    public virtual PayrollPeriod? PayrollPeriod { get; set; }
    public virtual ICollection<PayrollEmployeeResult> EmployeeResults { get; set; } =
        new List<PayrollEmployeeResult>();
}
