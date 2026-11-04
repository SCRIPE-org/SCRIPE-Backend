using Finance.Domain.Entities;

namespace Finance.Application.DTOs;

/// <summary>
/// Represents the IssueCustomerInvoiceRequest type.
/// </summary>
public sealed record IssueCustomerInvoiceRequest(
    string CustomerPartyId,
    string PayerPartyId,
    string? ReservationId,
    string? PriceSnapshotId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    string CurrencyCode,
    DateTime? DueAtUtc,
    string? Source,
    string? SourceReference,
    IReadOnlyList<FinanceInvoiceLineInput> Lines,
    string? IdempotencyKey = null);

/// <summary>
/// Represents the RecordExternalPaymentRequest type.
/// </summary>
public sealed record RecordExternalPaymentRequest(
    string PayerPartyId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    string? IdempotencyKey,
    string? ExternalReference,
    string? Reason);

/// <summary>
/// Represents the AllocatePaymentRequest type.
/// </summary>
public sealed record AllocatePaymentRequest(
    string InvoiceId,
    decimal Amount,
    string? IdempotencyKey = null);

/// <summary>
/// Represents the IssuePaymentReceiptRequest type.
/// </summary>
public sealed record IssuePaymentReceiptRequest(string? IdempotencyKey, string? Notes = null);

/// <summary>
/// Represents the RefundPaymentRequest type.
/// </summary>
public sealed record RefundPaymentRequest(
    string InvoiceId,
    decimal Amount,
    string? IdempotencyKey,
    string Reason,
    string? ExternalReference);

/// <summary>
/// Represents the FinanceInvoiceLineInput type.
/// </summary>
public sealed record FinanceInvoiceLineInput(
    string Description,
    InvoiceLineType LineType,
    decimal Quantity,
    decimal UnitAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    string? PriceSnapshotLineId = null);

/// <summary>
/// Represents the CustomerInvoiceResponse type.
/// </summary>
public sealed record CustomerInvoiceResponse(
    string Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    string CustomerPartyId,
    string PayerPartyId,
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
    IReadOnlyList<CustomerInvoiceLineResponse> Lines);

/// <summary>
/// Represents the CustomerInvoiceLineResponse type.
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
    string? PriceSnapshotLineId);

/// <summary>
/// Represents the CustomerInvoiceListResponse type.
/// </summary>
public sealed record CustomerInvoiceListResponse(
    string Id,
    string InvoiceNumber,
    InvoiceStatus Status,
    string PayerPartyId,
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
    DateTime? DueAtUtc);

/// <summary>
/// Represents the RecordedPaymentResponse type.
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
    string PayerPartyId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    DateTime RecordedAtUtc,
    string? ExternalReference,
    string? Reason,
    bool WasIdempotentReplay = false);

/// <summary>
/// Represents the PaymentAllocationResponse type.
/// </summary>
public sealed record PaymentAllocationResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    DateTime AllocatedAtUtc,
    bool WasIdempotentReplay = false);

/// <summary>
/// Represents the PaymentReceiptResponse type.
/// </summary>
public sealed record PaymentReceiptResponse(
    string Id,
    string PaymentId,
    string ReceiptNumber,
    DateTime IssuedAtUtc,
    bool WasIdempotentReplay = false);

/// <summary>
/// Represents the PaymentRefundResponse type.
/// </summary>
public sealed record PaymentRefundResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    string CurrencyCode,
    decimal Amount,
    string Reason,
    DateTime RefundedAtUtc,
    bool WasIdempotentReplay = false);

/// <summary>
/// Represents the RecordedPaymentTimelineResponse type.
/// </summary>
public sealed record RecordedPaymentTimelineResponse(
    RecordedPaymentResponse Payment,
    IReadOnlyList<PaymentAllocationResponse> Allocations,
    IReadOnlyList<PaymentReceiptResponse> Receipts,
    IReadOnlyList<PaymentRefundResponse> Refunds);
