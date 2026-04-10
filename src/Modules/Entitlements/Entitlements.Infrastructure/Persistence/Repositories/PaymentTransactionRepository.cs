using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IPaymentTransactionRepository.
/// </summary>
public class PaymentTransactionRepository : IPaymentTransactionRepository
{
    private readonly EntitlementsDbContext _db;

    public PaymentTransactionRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<PaymentTransaction?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetByInvoiceAsync(
        Guid invoiceId, CancellationToken ct = default)
    {
        return await _db.PaymentTransactions
            .AsNoTracking()
            .Where(t => t.InvoiceId == invoiceId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetByTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        return await _db.PaymentTransactions
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<PaymentTransaction?> GetByGatewayTransactionIdAsync(
        string gatewayTransactionId, CancellationToken ct = default)
    {
        return await _db.PaymentTransactions
            .FirstOrDefaultAsync(t =>
                t.GatewayTransactionId == gatewayTransactionId && !t.IsDeleted, ct);
    }

    public async Task AddAsync(PaymentTransaction transaction, CancellationToken ct = default)
    {
        await _db.PaymentTransactions.AddAsync(transaction, ct);
    }

}
