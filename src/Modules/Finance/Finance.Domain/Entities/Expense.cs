using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Finance.Domain.Expenses;

namespace Finance.Domain.Entities;

/// <summary>Company operating expense header scoped to tenant, legal entity, and optional org dimensions.</summary>
public class Expense : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid LegalEntityId { get; set; }

    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }

    [Required]
    public string ExpenseNumber { get; set; } = null!;

    [Required]
    public DateOnly ExpenseDate { get; set; }

    [Required]
    public string Description { get; set; } = null!;

    [Required]
    public Guid CategoryId { get; set; }

    public string? PayeeName { get; set; }
    public string? ReferenceNumber { get; set; }

    [Required]
    public string CurrencyCode { get; set; } = "EGP";

    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    [Required]
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Draft;

    [Required]
    public ExpensePaymentMode PaymentMode { get; set; } = ExpensePaymentMode.PaidImmediately;

    [Required]
    public ExpensePaymentStatus PaymentStatus { get; set; } = ExpensePaymentStatus.Pending;

    public Guid? SettlementAccountId { get; set; }
    public Guid? TaxAccountId { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }

    public DateTime? RejectedAt { get; set; }
    public Guid? RejectedBy { get; set; }
    public string? RejectionReason { get; set; }

    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public Guid? AccountingPeriodId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }

    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }

    public bool CanEdit => Status == ExpenseStatus.Draft && !IsDeleted;
    public bool CanSubmit => Status == ExpenseStatus.Draft && !IsDeleted;
    public bool CanApproveOrReject => Status == ExpenseStatus.Submitted && !IsDeleted;
    public bool CanPost => Status == ExpenseStatus.Approved && !JournalEntryId.HasValue && !IsDeleted;
    public bool CanCancel => Status != ExpenseStatus.Cancelled && !IsDeleted;
}
