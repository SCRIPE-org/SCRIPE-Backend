using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>Repository contract for line-level payment refund facts.</summary>
public interface IPaymentRefundLineRepository : IRepository<PaymentRefundLine, Guid>
{
    Task<IReadOnlyList<PaymentRefundLine>> GetByRefundIdAsync(
        Guid paymentRefundId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<PaymentRefundLine>> GetByRefundIdsAsync(
        IReadOnlyCollection<Guid> paymentRefundIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<PaymentRefundLine>> GetByInvoiceLineIdAsync(
        Guid customerInvoiceLineId,
        CancellationToken ct = default
    );
}
