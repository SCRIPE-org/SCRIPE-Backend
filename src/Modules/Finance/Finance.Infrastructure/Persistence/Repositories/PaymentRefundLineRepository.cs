using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for <see cref="PaymentRefundLine"/>.</summary>
public sealed class PaymentRefundLineRepository(FinanceDbContext context)
    : Repository<PaymentRefundLine, Guid>(context),
        IPaymentRefundLineRepository
{
    public async Task<IReadOnlyList<PaymentRefundLine>> GetByRefundIdAsync(
        Guid paymentRefundId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PaymentRefundId == paymentRefundId && !e.IsDeleted)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentRefundLine>> GetByRefundIdsAsync(
        IReadOnlyCollection<Guid> paymentRefundIds,
        CancellationToken ct = default
    )
    {
        if (paymentRefundIds.Count == 0)
            return [];

        return await AsNoTracking()
            .Where(e => paymentRefundIds.Contains(e.PaymentRefundId) && !e.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentRefundLine>> GetByInvoiceLineIdAsync(
        Guid customerInvoiceLineId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.CustomerInvoiceLineId == customerInvoiceLineId && !e.IsDeleted)
            .ToListAsync(ct);
}
