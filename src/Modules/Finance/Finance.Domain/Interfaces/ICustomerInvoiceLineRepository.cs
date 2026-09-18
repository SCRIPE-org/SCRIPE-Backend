using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

public interface ICustomerInvoiceLineRepository : IRepository<CustomerInvoiceLine, Guid>
{
    Task<IReadOnlyList<CustomerInvoiceLine>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken ct = default);
}

