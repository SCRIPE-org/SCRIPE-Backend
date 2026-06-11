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
            .IgnoreQueryFilters()
            .Include(i => i.LineItems)
            .Include(i => i.Transactions)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);
    }
 
    public async Task<IReadOnlyList<Invoice>> GetByTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        return await _db.Invoices
            .IgnoreQueryFilters()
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
            .IgnoreQueryFilters()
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
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.StripeInvoiceId == stripeInvoiceId && !i.IsDeleted, ct);
    }
 
    public async Task<Invoice?> GetByInvoiceNumberAsync(
        string invoiceNumber, CancellationToken ct = default)
    {
        return await _db.Invoices
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber && !i.IsDeleted, ct);
    }
 
    public async Task<IReadOnlyList<Invoice>> GetOverdueInvoicesAsync(
        DateTime asOfUtc, CancellationToken ct = default)
    {
        return await _db.Invoices
            .IgnoreQueryFilters()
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
        // Best-effort pre-save estimate. The REAL atomicity guarantee comes from
        // the database auto-increment on SequenceNumber (IDENTITY/SERIAL/SEQUENCE).
        // After SaveChangesAsync, the DB-assigned SequenceNumber is the authoritative value.
        // Using MAX (not COUNT) prevents gaps when invoices are soft-deleted.
        var maxSeq = await _db.Invoices
            .IgnoreQueryFilters()
            .Select(i => (int?)i.SequenceNumber)
            .MaxAsync(ct);
 
        return (maxSeq ?? 0) + 1;
    }
 
    public async Task<(IReadOnlyList<Invoice> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid? tenantId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var query = _db.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => !i.IsDeleted);

        if (tenantId.HasValue)
            query = query.Where(i => i.TenantId == tenantId.Value);

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<InvoiceStatus>(status, ignoreCase: true, out var statusEnum))
            query = query.Where(i => i.Status == statusEnum);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default)
    {
        await _db.Invoices.AddAsync(invoice, ct);
    }

}
