using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IInvoiceRepository.
/// </summary>
public class InvoiceRepository : IInvoiceRepository
{
    private readonly EntitlementsDbContext _db;

    public InvoiceRepository(EntitlementsDbContext db)
    {
        _db = db;
    }

    public async Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Invoices
            .Include(i => i.LineItems)
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Invoice>> GetByTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Include(i => i.LineItems)
            .Where(i => i.TenantId == tenantId && !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Invoice>> GetBySubscriptionAsync(
        Guid subscriptionId, CancellationToken ct = default)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Include(i => i.LineItems)
            .Where(i => i.SubscriptionId == subscriptionId && !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<Invoice?> GetByStripeInvoiceIdAsync(
        string stripeInvoiceId, CancellationToken ct = default)
    {
        return await _db.Invoices
            .FirstOrDefaultAsync(i => i.StripeInvoiceId == stripeInvoiceId && !i.IsDeleted, ct);
    }

    public async Task<Invoice?> GetByInvoiceNumberAsync(
        string invoiceNumber, CancellationToken ct = default)
    {
        return await _db.Invoices
            .FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber && !i.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Invoice>> GetOverdueInvoicesAsync(
        DateTime asOfUtc, CancellationToken ct = default)
    {
        return await _db.Invoices
            .AsNoTracking()
            .Where(i =>
                i.Status == InvoiceStatus.Pending &&
                i.DueDate != null &&
                i.DueDate < asOfUtc &&
                !i.IsDeleted)
            .OrderBy(i => i.DueDate)
            .ToListAsync(ct);
    }

    public async Task<int> GetNextSequenceNumberAsync(CancellationToken ct = default)
    {
        var maxNumber = await _db.Invoices
            .Where(i => !i.IsDeleted)
            .MaxAsync(i => (int?)i.Id.GetHashCode(), ct);

        // Use count-based sequencing for simplicity (unique per InvoiceNumber constraint)
        var count = await _db.Invoices.CountAsync(i => !i.IsDeleted, ct);
        return count + 1;
    }

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default)
    {
        await _db.Invoices.AddAsync(invoice, ct);
    }

}
