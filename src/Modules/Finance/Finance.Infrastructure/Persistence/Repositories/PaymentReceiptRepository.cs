using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the PaymentReceiptRepository type.
/// </summary>
public sealed class PaymentReceiptRepository(FinanceDbContext context)
    : Repository<PaymentReceipt, Guid>(context),
        IPaymentReceiptRepository
{
    public async Task<PaymentReceipt?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.IdempotencyKey == idempotencyKey, ct);

    public async Task<bool> ReceiptNumberExistsAsync(
        string receiptNumber,
        CancellationToken ct = default
    ) => await AsNoTracking().AnyAsync(entity => entity.ReceiptNumber == receiptNumber, ct);

    public async Task<IReadOnlyList<PaymentReceipt>> GetByRecordedPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(entity => entity.RecordedPaymentId == paymentId)
            .OrderBy(entity => entity.IssuedAtUtc)
            .ToListAsync(ct);
}
