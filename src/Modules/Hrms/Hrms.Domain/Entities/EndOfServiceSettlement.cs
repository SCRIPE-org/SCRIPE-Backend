using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// End-of-Service Benefit (EOSB) settlement, final dues reconciliation, and multi-department clearance checklist.
/// </summary>
public class EndOfServiceSettlement : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string SettlementNumber { get; set; } = string.Empty;
    public Guid StaffMemberId { get; set; }
    public DateOnly HireDate { get; set; }
    public DateOnly TerminationDate { get; set; }
    public EndOfServiceReason Reason { get; set; } = EndOfServiceReason.Resignation;
    public decimal ServiceYears { get; set; }

    [AuditRedacted]
    public decimal LastMonthlySalary { get; set; }

    [AuditRedacted]
    public decimal GratuityAmount { get; set; }
    public decimal UnusedLeaveDays { get; set; }

    [AuditRedacted]
    public decimal LeaveEncashmentAmount { get; set; }

    [AuditRedacted]
    public decimal UnpaidWagesAmount { get; set; }

    [AuditRedacted]
    public decimal OutstandingAdvanceDeduction { get; set; }

    [AuditRedacted]
    public decimal UnappliedPenaltyDeduction { get; set; }

    [AuditRedacted]
    public decimal OtherAdjustments { get; set; }

    [AuditRedacted]
    public decimal NetSettlementAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public EndOfServiceStatus Status { get; set; } = EndOfServiceStatus.Draft;

    // Clearance checklist
    public int OutstandingCustodyCount { get; set; }
    public bool CustodyCleared { get; set; }
    public bool FinanceCleared { get; set; }
    public bool HrCleared { get; set; }
    public bool SiteManagerCleared { get; set; }
    public string? ClearanceOverrideReason { get; set; }

    // Governance
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? FinalizedAtUtc { get; set; }
    public string? CalculationNotes { get; set; }
    public string LegalDisclaimer { get; set; } = string.Empty;

    public virtual StaffMember StaffMember { get; set; } = default!;
}
