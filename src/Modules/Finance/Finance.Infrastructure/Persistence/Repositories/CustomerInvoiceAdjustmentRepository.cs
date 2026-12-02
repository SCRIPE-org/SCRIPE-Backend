using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the CustomerInvoiceAdjustmentRepository type.
/// </summary>
public sealed class CustomerInvoiceAdjustmentRepository(FinanceDbContext context)
    : Repository<CustomerInvoiceAdjustment, Guid>(context),
        ICustomerInvoiceAdjustmentRepository
{
    public async Task<CustomerInvoiceAdjustment?> GetByReplacementPriceSnapshotIdAsync(
        Guid replacementPriceSnapshotId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                entity => entity.ReplacementPriceSnapshotId == replacementPriceSnapshotId,
                ct
            );
}
