using Finance.Domain.Entities;

namespace Finance.Application.DTOs;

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
    IReadOnlyList<FinanceInvoiceLineInput> Lines);

public sealed record RecordExternalPaymentRequest(
    string PayerPartyId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    string IdempotencyKey,
    string? ExternalReference,
    string? Reason);

public sealed record AllocatePaymentRequest(
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey);

public sealed record IssuePaymentReceiptRequest(string IdempotencyKey, string? Notes);

public sealed record RefundPaymentRequest(
    string InvoiceId,
    decimal Amount,
    string IdempotencyKey,
    string Reason,
    string? ExternalReference);

public sealed record FinanceInvoiceLineInput(
    string Description,
    InvoiceLineType LineType,
    decimal Quantity,
    decimal UnitAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    string? PriceSnapshotLineId = null);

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

public sealed record PaymentAllocationResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    decimal Amount,
    DateTime AllocatedAtUtc,
    bool WasIdempotentReplay = false);

public sealed record PaymentReceiptResponse(
    string Id,
    string PaymentId,
    string ReceiptNumber,
    DateTime IssuedAtUtc,
    bool WasIdempotentReplay = false);

public sealed record PaymentRefundResponse(
    string Id,
    string PaymentId,
    string InvoiceId,
    string CurrencyCode,
    decimal Amount,
    string Reason,
    DateTime RefundedAtUtc,
    bool WasIdempotentReplay = false);

public sealed record RecordedPaymentTimelineResponse(
    RecordedPaymentResponse Payment,
    IReadOnlyList<PaymentAllocationResponse> Allocations,
    IReadOnlyList<PaymentReceiptResponse> Receipts,
    IReadOnlyList<PaymentRefundResponse> Refunds);
