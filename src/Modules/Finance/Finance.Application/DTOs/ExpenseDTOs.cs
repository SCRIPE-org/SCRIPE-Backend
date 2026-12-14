using Finance.Domain.Expenses;

namespace Finance.Application.DTOs;

/// <summary>Input allocation line when creating or updating a draft expense.</summary>
public sealed record ExpenseLineRequest(
    string? CategoryId,
    string? ExpenseAccountId,
    string? Description,
    decimal Amount,
    string? BranchId = null,
    string? DepartmentId = null
);

/// <summary>Rendered expense allocation line with resolved account and category labels.</summary>
public sealed record ExpenseLineResponse(
    string Id,
    int LineNumber,
    string? CategoryId,
    string? CategoryNameEn,
    string? CategoryNameAr,
    string ExpenseAccountId,
    string AccountCode,
    string AccountNameEn,
    string AccountNameAr,
    string? Description,
    decimal Amount,
    string? BranchId,
    string? DepartmentId
);

/// <summary>Rendered receipt or supporting document attached to an expense.</summary>
public sealed record ExpenseAttachmentResponse(
    string Id,
    string Title,
    string FileName,
    string ContentType,
    long FileSize,
    string? Notes,
    DateTime CreatedAt
);

/// <summary>Rendered lifecycle/accounting audit timeline item for an expense.</summary>
public sealed record ExpenseHistoryResponse(
    string Id,
    string Action,
    ExpenseStatus? FromStatus,
    ExpenseStatus? ToStatus,
    string? ActorUserId,
    string? ActorDisplayName,
    string? Notes,
    string? MetadataJson,
    DateTime OccurredAtUtc
);

/// <summary>Directory summary row for an operating expense.</summary>
public sealed record ExpenseListResponse(
    string Id,
    string LegalEntityId,
    string ExpenseNumber,
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string CategoryCode,
    string CategoryNameEn,
    string CategoryNameAr,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    ExpenseStatus Status,
    ExpensePaymentMode PaymentMode,
    ExpensePaymentStatus PaymentStatus,
    string? BranchId,
    string? DepartmentId,
    string? JournalEntryId,
    string? JournalEntryNumber,
    int AttachmentsCount,
    DateTime CreatedAt,
    long RowVersion
);

/// <summary>Full operating expense detail with lines, attachments, and audit history.</summary>
public sealed record ExpenseDetailResponse(
    string Id,
    string LegalEntityId,
    string ExpenseNumber,
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string CategoryCode,
    string CategoryNameEn,
    string CategoryNameAr,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    ExpenseStatus Status,
    ExpensePaymentMode PaymentMode,
    ExpensePaymentStatus PaymentStatus,
    string? SettlementAccountId,
    string? SettlementAccountCode,
    string? SettlementAccountNameEn,
    string? SettlementAccountNameAr,
    string? TaxAccountId,
    string? TaxAccountCode,
    string? TaxAccountNameEn,
    string? TaxAccountNameAr,
    string? BranchId,
    string? DepartmentId,
    string? AccountingPeriodId,
    string? JournalEntryId,
    string? JournalEntryNumber,
    string? ReversalJournalEntryId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? ApprovedAt,
    string? ApprovedBy,
    DateTime? RejectedAt,
    string? RejectedBy,
    string? RejectionReason,
    DateTime? PostedAt,
    string? PostedBy,
    DateTime? CancelledAt,
    string? CancelledBy,
    string? CancellationReason,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? ModifiedAt,
    string? ModifiedBy,
    long RowVersion,
    IReadOnlyList<ExpenseLineResponse> Lines,
    IReadOnlyList<ExpenseAttachmentResponse> Attachments,
    IReadOnlyList<ExpenseHistoryResponse> History
);

/// <summary>Payload to create a draft company operating expense.</summary>
public sealed record CreateExpenseRequest(
    string LegalEntityId,
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal TaxAmount,
    ExpensePaymentMode PaymentMode,
    string? SettlementAccountId,
    string? TaxAccountId,
    string? BranchId,
    string? DepartmentId,
    IReadOnlyList<ExpenseLineRequest> Lines
);

/// <summary>Payload to update an existing draft operating expense.</summary>
public sealed record UpdateExpenseRequest(
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal TaxAmount,
    ExpensePaymentMode PaymentMode,
    string? SettlementAccountId,
    string? TaxAccountId,
    string? BranchId,
    string? DepartmentId,
    IReadOnlyList<ExpenseLineRequest> Lines,
    long RowVersion = 0
);

/// <summary>Payload for optional concurrency check and notes on submit/approve.</summary>
public sealed record ExpenseLifecycleActionRequest(
    string? Notes = null,
    long? RowVersion = null
);

/// <summary>Payload requiring a reason when rejecting an expense.</summary>
public sealed record RejectExpenseRequest(
    string Reason,
    long? RowVersion = null
);

/// <summary>Payload to post an approved expense to accounting.</summary>
public sealed record PostExpenseRequest(
    string? AccountingPeriodId = null,
    string? SettlementAccountId = null,
    long? RowVersion = null,
    string? IdempotencyKey = null
);

/// <summary>Payload to cancel an unposted expense or reverse+cancel a posted expense.</summary>
public sealed record CancelExpenseRequest(
    string Reason,
    string? ReversalPeriodId = null,
    DateOnly? ReversalDate = null,
    long? RowVersion = null
);
