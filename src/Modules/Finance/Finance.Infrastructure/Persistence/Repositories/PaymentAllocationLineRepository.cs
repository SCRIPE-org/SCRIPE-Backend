using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>Repository implementation for <see cref="PaymentAllocationLine"/>.</summary>
public sealed class PaymentAllocationLineRepository(FinanceDbContext context)
    : Repository<PaymentAllocationLine, Guid>(context),
        IPaymentAllocationLineRepository
{
    public async Task<IReadOnlyList<PaymentAllocationLine>> GetByAllocationIdAsync(
        Guid paymentAllocationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PaymentAllocationId == paymentAllocationId && !e.IsDeleted)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentAllocationLine>> GetByAllocationIdsAsync(
        IReadOnlyCollection<Guid> paymentAllocationIds,
        CancellationToken ct = default
    )
    {
        if (paymentAllocationIds.Count == 0)
            return [];

        return await AsNoTracking()
            .Where(e => paymentAllocationIds.Contains(e.PaymentAllocationId) && !e.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentAllocationLine>> GetByInvoiceLineIdAsync(
        Guid customerInvoiceLineId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.CustomerInvoiceLineId == customerInvoiceLineId && !e.IsDeleted)
            .ToListAsync(ct);
}
