using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the ICustomerInvoiceLineRepository type.
/// </summary>
public interface ICustomerInvoiceLineRepository : IRepository<CustomerInvoiceLine, Guid>
{
    Task<IReadOnlyList<CustomerInvoiceLine>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CustomerInvoiceLine>> GetByInvoiceIdsAsync(
        IReadOnlyCollection<Guid> invoiceIds,
        CancellationToken ct = default
    );
}
