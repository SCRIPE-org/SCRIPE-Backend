using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the ICustomerInvoiceAdjustmentRepository type.
/// </summary>
public interface ICustomerInvoiceAdjustmentRepository : IRepository<CustomerInvoiceAdjustment, Guid>
{
    Task<CustomerInvoiceAdjustment?> GetByReplacementPriceSnapshotIdAsync(
        Guid replacementPriceSnapshotId,
        CancellationToken ct = default
    );
}
