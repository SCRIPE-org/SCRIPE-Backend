namespace Core.Application.Documents;

/// <summary>
/// Immutable technology-independent payload for invoices, receipts, payslips, statements, and certificates.
/// Preserves historical legal/financial snapshot values at the moment of issuance.
/// </summary>
public sealed record TransactionalDocumentModel(
    TransactionalDocumentKind Kind,
    string DocumentNumber,
    string Title,
    string CurrencyCode,
    DateTime IssuedAtUtc,
    TransactionalContactBlock Issuer,
    TransactionalContactBlock Recipient,
    IReadOnlyList<TransactionalLineItem> LineItems,
    decimal Subtotal,
    decimal Total,
    string? Subtitle = null,
    DateTime? DueAtUtc = null,
    DateTime? PaidAtUtc = null,
    DateTime? PeriodStartUtc = null,
    DateTime? PeriodEndUtc = null,
    string? StatusLabel = null,
    bool IsPaidStatus = false,
    bool IsOverdueOrVoidStatus = false,
    string? PaymentMethod = null,
    string? PaymentReference = null,
    decimal DiscountTotal = 0m,
    decimal TaxTotal = 0m,
    decimal? AmountPaid = null,
    decimal? BalanceDue = null,
    string? TaxLabel = null,
    IReadOnlyList<TransactionalBreakdownLine>? AdditionalBreakdown = null,
    IReadOnlyList<KeyValuePair<string, string>>? MetadataFields = null,
    string? VerificationCode = null,
    string? VerificationQrPayload = null,
    IReadOnlyList<string>? Notes = null,
    IReadOnlyList<string>? Footnotes = null
);
