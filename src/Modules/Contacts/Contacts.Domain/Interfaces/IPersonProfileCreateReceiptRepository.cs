using Contacts.Domain.Entities;

namespace Contacts.Domain.Interfaces;

public interface IPartyPersonCreateReceiptRepository
{
    Task<PersonProfileCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    );
    Task AddAsync(PersonProfileCreateReceipt receipt, CancellationToken ct = default);
}
