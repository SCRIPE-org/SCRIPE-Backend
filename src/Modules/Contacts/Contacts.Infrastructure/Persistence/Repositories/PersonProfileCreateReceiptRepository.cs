using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Infrastructure.Persistence.Repositories;

public sealed class PartyPersonCreateReceiptRepository(ContactsDbContext context)
    : IPartyPersonCreateReceiptRepository
{
    public Task<PersonProfileCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    ) =>
        context
            .Set<PersonProfileCreateReceipt>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.KeyHash == keyHash, ct);

    public async Task AddAsync(PersonProfileCreateReceipt receipt, CancellationToken ct = default) =>
        await context.Set<PersonProfileCreateReceipt>().AddAsync(receipt, ct);
}
