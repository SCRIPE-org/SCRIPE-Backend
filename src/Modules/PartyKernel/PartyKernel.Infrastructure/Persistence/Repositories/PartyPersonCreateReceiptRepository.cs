using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

public sealed class PartyPersonCreateReceiptRepository(PartyKernelDbContext context)
    : IPartyPersonCreateReceiptRepository
{
    public Task<PartyPersonCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    ) =>
        context
            .Set<PartyPersonCreateReceipt>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.KeyHash == keyHash, ct);

    public async Task AddAsync(PartyPersonCreateReceipt receipt, CancellationToken ct = default) =>
        await context.Set<PartyPersonCreateReceipt>().AddAsync(receipt, ct);
}
