using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the IPaymentAllocationRepository type.
/// </summary>
public interface IPaymentAllocationRepository : IRepository<PaymentAllocation, Guid>
{
    Task<IReadOnlyList<PaymentAllocation>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<PaymentAllocation>> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    );
    Task<decimal> GetTotalByPaymentAndInvoiceAsync(
        Guid paymentId,
        Guid invoiceId,
        CancellationToken ct = default
    );
    Task<PaymentAllocation?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
}
