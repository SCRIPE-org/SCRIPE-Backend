using Core.Domain.Enums;
using Finance.Domain.Entities;

namespace Finance.Application.DTOs;

/// <summary>
/// Explicit line-level settlement or refund attribution targeting an invoice line.
/// </summary>
public sealed record PaymentLineAttributionInput(string InvoiceLineId, decimal Amount);

/// <summary>
/// Line-level settlement or refund attribution included on allocation/refund responses.
/// </summary>
public sealed record PaymentLineAttributionResponse(
    string InvoiceLineId,
    decimal Amount,
    string? BranchId = null,
    string? FacilityResourceProfileId = null
);

/// <summary>
/// Request payload to issue a Finance-owned customer invoice.
/// </summary>
public sealed record IssueCustomerInvoiceRequest(
    string CustomerContactId,
    string PayerContactId,
    string? ReservationId,
    string? PriceSnapshotId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    string CurrencyCode,
    DateTime? DueAtUtc,
    string? Source,
    string? SourceReference,
    IReadOnlyList<FinanceInvoiceLineInput> Lines,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Request payload to record an external or manual payment fact.
/// </summary>
public sealed record RecordExternalPaymentRequest(
    string PayerContactId,
    string? ReservationId,
    string? SchedulableResourceId,
    string? FacilityResourceProfileId,
    PaymentMethod Method,
    string CurrencyCode,
    decimal Amount,
    string? ExternalReference,
    string? Reason,
    OperationalScopeLevel ScopeLevel = OperationalScopeLevel.Tenant,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);

/// <summary>
/// Request payload to allocate an unallocated recorded payment to a customer invoice.
/// </summary>
public sealed record AllocatePaymentRequest(
    string InvoiceId,
    decimal Amount,
    IReadOnlyList<PaymentLineAttributionInput>? LineAllocations = null
);

/// <summary>
/// Request payload to issue a payment receipt acknowledgement.
/// </summary>
public sealed record IssuePaymentReceiptRequest(string? Notes = null);

/// <summary>
/// Request payload to record a refund against a payment and invoice pair.
/// </summary>
public sealed record RefundPaymentRequest(
    string InvoiceId,
    decimal Amount,
    string Reason,
    string? ExternalReference,
    IReadOnlyList<PaymentLineAttributionInput>? LineRefunds = null
);

/// <summary>
/// Line item definition inside an invoice issuance request.
/// </summary>
public sealed record FinanceInvoiceLineInput(
    string Description,
    InvoiceLineType LineType,
    decimal Quantity,
    decimal UnitAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    string? PriceSnapshotLineId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? FacilityResourceProfileId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
);
