using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the PaymentAllocationRepository type.
/// </summary>
public sealed class PaymentAllocationRepository
    : Repository<PaymentAllocation, Guid>,
        IPaymentAllocationRepository
{
    public PaymentAllocationRepository(FinanceDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<PaymentAllocation>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.InvoiceId == invoiceId).ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentAllocation>> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.PaymentId == paymentId).ToListAsync(ct);

    public Task<PaymentAllocation?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) => AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);

    public async Task<decimal> GetTotalByPaymentAndInvoiceAsync(
        Guid paymentId,
        Guid invoiceId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PaymentId == paymentId && e.InvoiceId == invoiceId)
            .Select(e => (decimal?)e.Amount)
            .SumAsync(ct)
        ?? 0m;
}
