using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Interfaces;

public interface IPartyPersonCreateReceiptRepository
{
    Task<PartyPersonCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    );
    Task AddAsync(PartyPersonCreateReceipt receipt, CancellationToken ct = default);
}
