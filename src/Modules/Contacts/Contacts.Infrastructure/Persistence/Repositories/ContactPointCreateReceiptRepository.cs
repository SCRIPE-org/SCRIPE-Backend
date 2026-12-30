using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Infrastructure.Persistence.Repositories;

public sealed class ContactPointCreateReceiptRepository(ContactsDbContext context)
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
