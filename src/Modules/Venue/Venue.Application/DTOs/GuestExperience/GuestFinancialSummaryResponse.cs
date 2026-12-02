namespace Venue.Application.DTOs;

/// <summary>
/// Sanitized, customer-permitted financial summary for a guest reservation view.
/// Excludes internal IDs, invoice IDs, and ledger line details.
/// </summary>
public sealed record GuestFinancialSummaryResponse(
    string? InvoiceNumber,
    string CurrencyCode,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    string Status
);
