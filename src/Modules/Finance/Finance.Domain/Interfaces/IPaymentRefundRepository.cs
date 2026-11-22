using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the IPaymentRefundRepository type.
/// </summary>
public interface IPaymentRefundRepository : IRepository<PaymentRefund, Guid>
{
    Task<PaymentRefund?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
    Task<decimal> GetTotalByPaymentAndInvoiceAsync(
        Guid paymentId,
        Guid invoiceId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<PaymentRefund>> GetByRecordedPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    );
}
