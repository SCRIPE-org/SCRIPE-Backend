using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

public interface IPaymentReceiptRepository : IRepository<PaymentReceipt, Guid>
{
    Task<PaymentReceipt?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
    Task<bool> ReceiptNumberExistsAsync(string receiptNumber, CancellationToken ct = default);
}
