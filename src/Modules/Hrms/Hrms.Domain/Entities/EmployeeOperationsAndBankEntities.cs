using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

public class EmployeeAdvance : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string AdvanceNumber { get; set; } = string.Empty;
    public Guid StaffMemberId { get; set; }

    [AuditRedacted]
    public decimal PrincipalAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public int InstallmentCount { get; set; } = 1;

    [AuditRedacted]
    public decimal InstallmentAmount { get; set; }

    [AuditRedacted]
    public decimal RepaidAmount { get; set; }

    [AuditRedacted]
    public decimal RemainingBalance { get; set; }
    public int FirstDeductionYear { get; set; }
    public int FirstDeductionMonth { get; set; }
    public string? Reason { get; set; }
    public EmployeeAdvanceStatus Status { get; set; } = EmployeeAdvanceStatus.Draft;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset? DisbursedAtUtc { get; set; }
    public string? DisbursementReference { get; set; }
    public string? DisbursementMethod { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual ICollection<EmployeeAdvanceRepayment> Repayments { get; set; } =
        new List<EmployeeAdvanceRepayment>();
}

public class EmployeeAdvanceRepayment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid EmployeeAdvanceId { get; set; }
    public int InstallmentNumber { get; set; }
    public int DueYear { get; set; }
    public int DueMonth { get; set; }

    [AuditRedacted]
    public decimal ScheduledAmount { get; set; }

    [AuditRedacted]
    public decimal PaidAmount { get; set; }
    public AdvanceRepaymentStatus Status { get; set; } = AdvanceRepaymentStatus.Scheduled;
    public Guid? PayrollRunId { get; set; }
    public DateTimeOffset? PaidAtUtc { get; set; }
    public string? Reference { get; set; }

    public virtual EmployeeAdvance Advance { get; set; } = default!;
    public virtual PayrollRun? PayrollRun { get; set; }
}

public class EmployeePenalty : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string PenaltyNumber { get; set; } = string.Empty;
    public Guid StaffMemberId { get; set; }
    public DateOnly IncidentDate { get; set; }
    public EmployeePenaltyType PenaltyType { get; set; } = EmployeePenaltyType.FixedAmount;
    public decimal DaysDeducted { get; set; }

    [AuditRedacted]
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public string Reason { get; set; } = string.Empty;
    public string? PolicyReference { get; set; }
    public int ApplyYear { get; set; }
    public int ApplyMonth { get; set; }
    public EmployeePenaltyStatus Status { get; set; } = EmployeePenaltyStatus.Draft;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? PayrollRunId { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual PayrollRun? PayrollRun { get; set; }
}

public class EmployeeCustody : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string CustodyNumber { get; set; } = string.Empty;
    public Guid StaffMemberId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? ConstructionSiteId { get; set; }
    public string AssetCategory { get; set; } = string.Empty;
    public string AssetName { get; set; } = string.Empty;
    public string AssetCode { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }

    [AuditRedacted]
    public decimal? EstimatedValue { get; set; }
    public string Currency { get; set; } = "EGP";
    public DateOnly IssuedDate { get; set; }
    public DateOnly? ExpectedReturnDate { get; set; }
    public string? ConditionAtIssue { get; set; }
    public EmployeeCustodyStatus Status { get; set; } = EmployeeCustodyStatus.Issued;
    public DateOnly? ReturnedDate { get; set; }
    public string? ConditionAtReturn { get; set; }
    public string? ReturnNotes { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual HrmsProject? Project { get; set; }
    public virtual ConstructionSite? ConstructionSite { get; set; }
}

public class PayrollBankPaymentBatch : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public Guid PayrollRunId { get; set; }
    public Guid PayrollPeriodId { get; set; }
    public BankPaymentFileFormat Format { get; set; } = BankPaymentFileFormat.GenericCsv;
    public BankPaymentBatchStatus Status { get; set; } = BankPaymentBatchStatus.Generated;
    public int TotalEmployeesCount { get; set; }
    public int EligibleCount { get; set; }
    public int ExcludedCount { get; set; }

    [AuditRedacted]
    public decimal TotalNetAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? GeneratedBy { get; set; }
    public int DownloadCount { get; set; }
    public DateTimeOffset? LastDownloadedAtUtc { get; set; }
    public string? VoidReason { get; set; }

    public virtual PayrollRun PayrollRun { get; set; } = default!;
    public virtual PayrollPeriod PayrollPeriod { get; set; } = default!;
    public virtual ICollection<PayrollBankPaymentItem> Items { get; set; } =
        new List<PayrollBankPaymentItem>();
}

public class PayrollBankPaymentItem : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid BatchId { get; set; }
    public Guid StaffMemberId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public PayrollPaymentChannel PaymentChannel { get; set; } = PayrollPaymentChannel.BankTransfer;
    public string? BankName { get; set; }
    public string? BankBranchCode { get; set; }

    [AuditRedacted]
    public string? MaskedAccountNumber { get; set; }

    [AuditRedacted]
    public string? MaskedIban { get; set; }

    [AuditRedacted]
    public string? AccountHolderName { get; set; }

    [AuditRedacted]
    public decimal NetPayableAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public BankPaymentItemValidationStatus ValidationStatus { get; set; } =
        BankPaymentItemValidationStatus.Eligible;
    public string? ValidationMessage { get; set; }

    public virtual PayrollBankPaymentBatch Batch { get; set; } = default!;
    public virtual StaffMember StaffMember { get; set; } = default!;
}
