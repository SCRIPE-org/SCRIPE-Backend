using Contacts.Domain.Entities;

namespace Contacts.Domain.Interfaces;

public interface IContactPointCreateReceiptRepository
{
    Task<ContactPointCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    );
    Task AddAsync(ContactPointCreateReceipt receipt, CancellationToken ct = default);
}
