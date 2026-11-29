using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

public interface IPartyOrganizationCreateReceiptRepository
{
    Task<PartyOrganizationCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    );
    Task AddAsync(PartyOrganizationCreateReceipt receipt, CancellationToken ct = default);
}
