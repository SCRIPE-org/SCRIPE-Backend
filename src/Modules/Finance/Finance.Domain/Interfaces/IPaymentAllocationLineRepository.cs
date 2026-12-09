using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>Repository contract for line-level payment allocation facts.</summary>
public interface IPaymentAllocationLineRepository : IRepository<PaymentAllocationLine, Guid>
{
    Task<IReadOnlyList<PaymentAllocationLine>> GetByAllocationIdAsync(
        Guid paymentAllocationId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<PaymentAllocationLine>> GetByAllocationIdsAsync(
        IReadOnlyCollection<Guid> paymentAllocationIds,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<PaymentAllocationLine>> GetByInvoiceLineIdAsync(
        Guid customerInvoiceLineId,
        CancellationToken ct = default
    );
}
