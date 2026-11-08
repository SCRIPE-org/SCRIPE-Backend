using Core.Application.Abstractions;

namespace Academy.Application.DTOs;

/// <summary>
/// Operational Fee & Receivable item linking Academy enrollment to Finance-owned billing truth.
/// </summary>
public sealed record AcademyFeeReceivableItemDto(
    Guid EnrollmentId,
    Guid AthleteId,
    string? AthleteNameEn,
    string? AthleteNameAr,
    Guid OfferingId,
    string OfferingNameEn,
    string OfferingNameAr,
    Guid ProgramId,
    string ProgramNameEn,
    Guid BranchId,
    DateOnly EnrollmentDate,
    string EnrollmentStatus,
    string BillingStatus,
    decimal QuoteAmount,
    string PriceCurrency,
    string? FinanceInvoiceReference,
    string? FinanceInvoiceStatus,
    decimal TotalInvoicedAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    DateTime? IssuedAtUtc,
    DateTime? DueAtUtc,
    bool IsOverdue,
    int DaysOverdue,
    Guid? PayerPartyId,
    string? Notes,
    IReadOnlyList<FinancePaymentAllocationSummaryDto> Allocations);

/// <summary>
/// Authoritative financial summary grouped strictly by currency.
/// Multi-currency aggregation is prohibited (e.g. SAR and USD must never be summed directly).
/// </summary>
public sealed record AcademyFeesSummaryByCurrencyDto(
    string CurrencyCode,
    decimal TotalInvoiced,
    decimal TotalPaid,
    decimal TotalOutstanding,
    decimal TotalOverdue,
    int InvoicedCount,
    int PaidCount,
    int OutstandingCount,
    int OverdueCount,
    int WaivedCount,
    int UnbilledCount);

/// <summary>
/// Paged response for Academy Fees & Receivables with currency-specific totals,
/// as-of timestamp, and explicit blocked capability disclosures.
/// </summary>
public sealed record AcademyFeesReceivablesResponse(
    IReadOnlyList<AcademyFeeReceivableItemDto> Items,
    IReadOnlyList<AcademyFeesSummaryByCurrencyDto> Summaries,
    int TotalCount,
    int Page,
    int PageSize,
    DateTime AsOfUtc,
    IReadOnlyList<string> BlockedCapabilities);
