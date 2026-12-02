using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the PaymentRefundRepository type.
/// </summary>
public sealed class PaymentRefundRepository(FinanceDbContext context)
    : Repository<PaymentRefund, Guid>(context),
        IPaymentRefundRepository
{
    public async Task<PaymentRefund?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.IdempotencyKey == idempotencyKey, ct);

    public async Task<decimal> GetTotalByPaymentAndInvoiceAsync(
        Guid paymentId,
        Guid invoiceId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(entity =>
                entity.RecordedPaymentId == paymentId && entity.CustomerInvoiceId == invoiceId
            )
            .Select(entity => (decimal?)entity.Amount)
            .SumAsync(ct)
        ?? 0m;

    public async Task<IReadOnlyList<PaymentRefund>> GetByRecordedPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(entity => entity.RecordedPaymentId == paymentId)
            .OrderBy(entity => entity.RefundedAtUtc)
            .ToListAsync(ct);
}
