

namespace Entitlements.Application.DTOs;

/// <summary>Full invoice response (GET by ID).</summary>
public record InvoiceResponse(
    string Id,
    string TenantId,
    string TenantName,
    string? SubscriptionId,
    string InvoiceNumber,
    string Currency,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal Total,
    string Status,
    DateTime? DueDate,
    DateTime? PaidAt,
    string BillingCycle,
    string? StripeInvoiceId,
    string? PdfUrl,
    string? Notes,
    DateTime CreatedAt,
    IReadOnlyList<InvoiceLineItemResponse> LineItems,
    IReadOnlyList<PaymentTransactionResponse> Transactions
);

/// <summary>Lightweight invoice list response.</summary>
public record InvoiceListResponse(
    string Id,
    string TenantId,
    string TenantName,
    string InvoiceNumber,
    string Currency,
    decimal Total,
    string Status,
    DateTime? DueDate,
    DateTime? PaidAt,
    string BillingCycle,
    DateTime CreatedAt
);

/// <summary>Invoice line item response.</summary>
public record InvoiceLineItemResponse(
    string Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal Total
);

/// <summary>Full payment transaction response.</summary>
public record PaymentTransactionResponse(
    string Id,
    string InvoiceId,
    string TenantId,
    string Gateway,
    string? GatewayTransactionId,
    string? GatewayCustomerId,
    decimal Amount,
    string Currency,
    string Status,
    string? FailureReason,
    DateTime? ProcessedAt,
    DateTime? RefundedAt,
    DateTime CreatedAt
);
