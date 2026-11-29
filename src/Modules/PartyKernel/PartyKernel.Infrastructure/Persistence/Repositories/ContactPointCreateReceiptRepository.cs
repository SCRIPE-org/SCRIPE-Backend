using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

public sealed class ContactPointCreateReceiptRepository(PartyKernelDbContext context)
    : IContactPointCreateReceiptRepository
{
    public Task<ContactPointCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    ) =>
        context
            .Set<ContactPointCreateReceipt>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.KeyHash == keyHash, ct);

    public async Task AddAsync(ContactPointCreateReceipt receipt, CancellationToken ct = default) =>
        await context.Set<ContactPointCreateReceipt>().AddAsync(receipt, ct);
}
