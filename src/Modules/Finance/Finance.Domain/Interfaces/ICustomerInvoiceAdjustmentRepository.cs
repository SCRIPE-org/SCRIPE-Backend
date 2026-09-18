using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

public interface ICustomerInvoiceAdjustmentRepository : IRepository<CustomerInvoiceAdjustment, Guid>
{
    Task<CustomerInvoiceAdjustment?> GetByReplacementPriceSnapshotIdAsync(
        Guid replacementPriceSnapshotId,
        CancellationToken ct = default);
}
