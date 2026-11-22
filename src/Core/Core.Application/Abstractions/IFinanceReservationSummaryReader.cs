using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal neutral financial summary for a reservation, owned by Finance.
/// Never Finance's internal entities or repositories — cross-module access only.
/// </summary>
public sealed record FinanceReservationSummary(
    Guid ReservationId,
    string? InvoiceNumber,
    string CurrencyCode,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    string Status
);

/// <summary>
/// Cross-module read access to Finance receivables for a reservation.
/// </summary>
public interface IFinanceReservationSummaryReader
{
    Task<Result<FinanceReservationSummary?>> GetSummaryByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    );
}
