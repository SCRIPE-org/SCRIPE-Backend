using Core.Domain.Enums;
using Finance.Domain.Entities;

namespace Finance.Application.DTOs;

/// <summary>
/// Detailed customer invoice projection with caller-visible lines and redacted cross-branch rollup.
/// </summary>
public sealed record CustomerInvoiceResponse(
    string Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    string CustomerContactId,
    string PayerContactId,
    string? ReservationId,
    string? PriceSnapshotId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal AdjustmentAmount,
    decimal EffectiveTotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    decimal CreditAmount,
    DateTime IssuedAtUtc,
    DateTime? DueAtUtc,
    string? Source,
    string? SourceReference,
    IReadOnlyList<CustomerInvoiceLineResponse> Lines,
    string? PayerDisplayName = null,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null,
    bool HasRedactedLines = false,
    decimal RedactedLinesAmount = 0m,
    int RedactedLinesCount = 0
);

/// <summary>
/// Single customer invoice line projection (or redacted cross-branch rollup line when
/// <see cref="IsRedacted"/> is <see langword="true"/>).
/// </summary>
public sealed record CustomerInvoiceLineResponse(
    string Id,
    string InvoiceId,
    string Description,
    InvoiceLineType LineType,
    decimal Quantity,
    decimal UnitAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    int SortOrder,
    string? PriceSnapshotLineId,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? FacilityResourceProfileId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null,
    decimal AllocatedAmount = 0m,
    decimal RefundedAmount = 0m,
    decimal OutstandingAmount = 0m,
    bool IsRedacted = false
);

/// <summary>
/// Summary customer invoice projection used in paginated lists.
/// </summary>
public sealed record CustomerInvoiceListResponse(
    string Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    string PayerContactId,
    string? ReservationId,
    string? SchedulableResourceId,
    string CurrencyCode,
    decimal TotalAmount,
    decimal AdjustmentAmount,
    decimal EffectiveTotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    decimal CreditAmount,
    DateTime IssuedAtUtc,
    DateTime? DueAtUtc,
    string? PayerDisplayName = null,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Recorded payment projection.
/// </summary>
public sealed record RecordedPaymentResponse(
    string Id,
    string PaymentNumber,
    PaymentStatus Status,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    decimal AllocatedAmount,
    decimal UnallocatedAmount,
    string PayerContactId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    DateTime RecordedAtUtc,
    string? ExternalReference,
    string? Reason,
    bool WasIdempotentReplay = false,
    string? PayerDisplayName = null,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Payment allocation projection.
/// </summary>
public sealed record PaymentAllocationResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    DateTime AllocatedAtUtc,
    bool WasIdempotentReplay = false,
    IReadOnlyList<PaymentLineAttributionResponse>? LineAllocations = null
);

/// <summary>
/// Payment receipt acknowledgement projection.
/// </summary>
public sealed record PaymentReceiptResponse(
    string Id,
    string PaymentId,
    string ReceiptNumber,
    DateTime IssuedAtUtc,
    bool WasIdempotentReplay = false
);

/// <summary>
/// Payment refund projection.
/// </summary>
public sealed record PaymentRefundResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    string CurrencyCode,
    decimal Amount,
    string Reason,
    DateTime RefundedAtUtc,
    bool WasIdempotentReplay = false,
    IReadOnlyList<PaymentLineAttributionResponse>? LineRefunds = null
);

/// <summary>
/// Append-only timeline of allocations, receipts, and refunds for one recorded payment.
/// </summary>
public sealed record RecordedPaymentTimelineResponse(
    RecordedPaymentResponse Payment,
    IReadOnlyList<PaymentAllocationResponse> Allocations,
    IReadOnlyList<PaymentReceiptResponse> Receipts,
    IReadOnlyList<PaymentRefundResponse> Refunds
);
