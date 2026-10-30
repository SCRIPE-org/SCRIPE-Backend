using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal financial invoice summary returned by Finance module to other modules.
/// </summary>
public sealed record FinanceInvoiceSummaryDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string Status,
    decimal TotalAmount,
    string CurrencyCode,
    Guid CustomerPartyId,
    Guid PayerPartyId,
    string? SourceReference,
    DateTime IssuedAtUtc);

/// <summary>
/// Cross-module public contract for Finance module integration.
/// Enforces accounting truth: only Finance may create invoices, generate invoice numbers,
/// and record receivables.
/// </summary>
public interface IFinanceContract
{
    /// <summary>
    /// Creates a Finance-owned customer invoice for an academy enrollment under stable idempotency key.
    /// Returns existing invoice if called repeatedly with the same enrollment/idempotency key.
    /// </summary>
    Task<Result<FinanceInvoiceSummaryDto>> CreateEnrollmentInvoiceAsync(
        Guid tenantId,
        Guid enrollmentId,
        Guid customerPartyId,
        Guid payerPartyId,
        decimal amount,
        string currencyCode,
        string description,
        string idempotencyKey,
        CancellationToken ct = default);

    /// <summary>
    /// Reconciles an invoice's status and financial state by its canonical Finance invoice number.
    /// </summary>
    Task<Result<FinanceInvoiceSummaryDto?>> GetInvoiceByReferenceAsync(
        Guid tenantId,
        string invoiceReference,
        CancellationToken ct = default);
}
