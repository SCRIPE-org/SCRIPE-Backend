using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the IPaymentReceiptRepository type.
/// </summary>
public interface IPaymentReceiptRepository : IRepository<PaymentReceipt, Guid>
{
    Task<PaymentReceipt?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
    Task<bool> ReceiptNumberExistsAsync(string receiptNumber, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentReceipt>> GetByRecordedPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    );
}
