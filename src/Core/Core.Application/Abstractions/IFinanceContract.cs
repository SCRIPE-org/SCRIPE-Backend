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
    Guid CustomerContactId,
    Guid PayerContactId,
    string? SourceReference,
    DateTime IssuedAtUtc
);

/// <summary>
/// Authoritative payment allocation fact linked to a receivable.
/// </summary>
public sealed record FinancePaymentAllocationSummaryDto(
    Guid PaymentId,
    string PaymentNumber,
    decimal Amount,
    string CurrencyCode,
    DateTime AllocatedAtUtc,
    string? ReceiptNumber
);

/// <summary>
/// Complete authoritative financial receivable details owned exclusively by Finance.
/// Academy reads this projection; it never computes or assumes payment state.
/// </summary>
public sealed record FinanceReceivableDetailsDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string Status,
    decimal TotalAmount,
    decimal AdjustmentAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    string CurrencyCode,
    Guid CustomerContactId,
    Guid PayerContactId,
    string? Source,
    string? SourceReference,
    DateTime IssuedAtUtc,
    DateTime? DueAtUtc,
    bool IsOverdue,
    int DaysOverdue,
    DateTime AsOfUtc,
    IReadOnlyList<FinancePaymentAllocationSummaryDto> Allocations
);

/// <summary>
/// Documented architectural gap contract for installment obligations.
/// Finance module does not yet have an installment engine aggregate;
/// operations requiring installments must be explicitly handled as BLOCKED.
/// </summary>
public interface IFinanceInstallmentContract
{
    Task<Result<IReadOnlyList<FinanceInstallmentDto>>> GetInstallmentScheduleAsync(
        Guid tenantId,
        Guid invoiceId,
        CancellationToken ct = default
    );
}

public sealed record FinanceInstallmentDto(
    Guid InstallmentId,
    Guid InvoiceId,
    int InstallmentNumber,
    decimal Amount,
    string CurrencyCode,
    DateTime DueDateUtc,
    string Status,
    decimal PaidAmount,
    DateTime? PaidAtUtc
);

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
        Guid customerContactId,
        Guid payerContactId,
        decimal amount,
        string currencyCode,
        string description,
        string idempotencyKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reconciles an invoice's status and financial state by its canonical Finance invoice number.
    /// </summary>
    Task<Result<FinanceInvoiceSummaryDto?>> GetInvoiceByReferenceAsync(
        Guid tenantId,
        string invoiceReference,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns authoritative detailed receivable state for an invoice reference (number or source key).
    /// </summary>
    Task<Result<FinanceReceivableDetailsDto?>> GetReceivableDetailsByReferenceAsync(
        Guid tenantId,
        string invoiceReference,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns authoritative detailed receivable states for a batch of source references (e.g. enrollment keys).
    /// </summary>
    Task<Result<IReadOnlyList<FinanceReceivableDetailsDto>>> GetReceivablesBySourceReferencesAsync(
        Guid tenantId,
        IEnumerable<string> sourceReferences,
        CancellationToken ct = default
    );
}
