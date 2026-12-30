using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence.Repositories;

public sealed class PersonProfileCreateReceiptRepository(ContactsDbContext context)
    : IPersonProfileCreateReceiptRepository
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

    public async Task AddAsync(
        PersonProfileCreateReceipt receipt,
        CancellationToken ct = default
    ) => await context.Set<PersonProfileCreateReceipt>().AddAsync(receipt, ct);
}
