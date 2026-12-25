using Contacts.Domain.Entities;

namespace Contacts.Domain.Interfaces;

public interface IPartyOrganizationCreateReceiptRepository
{
    Task<OrganizationProfileCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    );
    Task AddAsync(OrganizationProfileCreateReceipt receipt, CancellationToken ct = default);
}
