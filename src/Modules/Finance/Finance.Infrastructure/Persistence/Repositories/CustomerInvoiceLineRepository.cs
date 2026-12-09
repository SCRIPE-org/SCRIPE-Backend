using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the CustomerInvoiceLineRepository type.
/// </summary>
public sealed class CustomerInvoiceLineRepository
    : Repository<CustomerInvoiceLine, Guid>,
        ICustomerInvoiceLineRepository
{
    public CustomerInvoiceLineRepository(FinanceDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<CustomerInvoiceLine>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.InvoiceId == invoiceId)
            .OrderBy(e => e.SortOrder)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CustomerInvoiceLine>> GetByInvoiceIdsAsync(
        IReadOnlyCollection<Guid> invoiceIds,
        CancellationToken ct = default
    )
    {
        if (invoiceIds.Count == 0)
            return [];

        return await AsNoTracking()
            .Where(e => invoiceIds.Contains(e.InvoiceId))
            .OrderBy(e => e.InvoiceId)
            .ThenBy(e => e.SortOrder)
            .ToListAsync(ct);
    }
}
