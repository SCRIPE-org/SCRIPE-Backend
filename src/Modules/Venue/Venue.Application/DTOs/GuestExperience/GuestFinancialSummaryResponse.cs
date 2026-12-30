namespace Venue.Application.DTOs;

/// <summary>
/// Sanitized, customer-permitted financial summary for a guest reservation view.
/// Excludes internal IDs, invoice IDs, and ledger line details.
/// <c>CurrencyCode</c> and monetary amounts are nullable so externally settled or unavailable
/// states never fabricate <c>0</c> or a hardcoded currency code.
/// </summary>
public sealed record GuestFinancialSummaryResponse(
    string? InvoiceNumber,
    string? CurrencyCode,
    decimal? TotalAmount,
    decimal? PaidAmount,
    decimal? OutstandingAmount,
    string Status
);
