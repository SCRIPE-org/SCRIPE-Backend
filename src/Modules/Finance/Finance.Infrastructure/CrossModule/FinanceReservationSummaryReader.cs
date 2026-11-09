using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Domain.Interfaces;

namespace Finance.Infrastructure.CrossModule;

/// <summary>
/// Cross-module reader implementing <see cref="IFinanceReservationSummaryReader"/>.
/// Maps the internal <c>CustomerInvoice</c> to a neutral <see cref="FinanceReservationSummary"/>.
/// Never leaks internal Finance entities, change tracker, or EF configurations outside Finance.
/// </summary>
public sealed class FinanceReservationSummaryReader : IFinanceReservationSummaryReader
{
    private readonly ICustomerInvoiceRepository _invoiceRepository;

    public FinanceReservationSummaryReader(ICustomerInvoiceRepository invoiceRepository)
    {
        _invoiceRepository = invoiceRepository;
    }

    public async Task<Result<FinanceReservationSummary?>> GetSummaryByReservationIdAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || reservationId == Guid.Empty)
        {
            return Result.Success<FinanceReservationSummary?>(null);
        }

        var invoice = await _invoiceRepository.GetByReservationIdForTenantAsync(
            tenantId,
            reservationId,
            ct
        );
        if (invoice is null)
        {
            return Result.Success<FinanceReservationSummary?>(null);
        }

        var summary = new FinanceReservationSummary(
            ReservationId: reservationId,
            InvoiceNumber: invoice.InvoiceNumber,
            CurrencyCode: invoice.CurrencyCode,
            TotalAmount: invoice.EffectiveTotalAmount,
            PaidAmount: invoice.PaidAmount,
            OutstandingAmount: invoice.OutstandingAmount,
            Status: invoice.Status.ToString()
        );

        return Result.Success<FinanceReservationSummary?>(summary);
    }
}
