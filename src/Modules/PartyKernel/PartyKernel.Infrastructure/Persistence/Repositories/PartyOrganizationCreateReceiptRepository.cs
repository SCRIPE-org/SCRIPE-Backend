using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

public sealed class PartyOrganizationCreateReceiptRepository(PartyKernelDbContext context)
    : IPartyOrganizationCreateReceiptRepository
{
    public Task<PartyOrganizationCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    ) =>
        context
            .Set<PartyOrganizationCreateReceipt>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.KeyHash == keyHash, ct);

    public async Task AddAsync(
        PartyOrganizationCreateReceipt receipt,
        CancellationToken ct = default
    ) => await context.Set<PartyOrganizationCreateReceipt>().AddAsync(receipt, ct);
}
