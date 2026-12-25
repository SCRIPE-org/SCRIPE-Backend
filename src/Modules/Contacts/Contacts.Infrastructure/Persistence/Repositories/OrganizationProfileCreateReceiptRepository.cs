using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Infrastructure.Persistence.Repositories;

public sealed class PartyOrganizationCreateReceiptRepository(ContactsDbContext context)
    : IPartyOrganizationCreateReceiptRepository
{
    public Task<OrganizationProfileCreateReceipt?> FindAsync(
        Guid tenantId,
        string keyHash,
        CancellationToken ct = default
    ) =>
        context
            .Set<OrganizationProfileCreateReceipt>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.KeyHash == keyHash, ct);

    public async Task AddAsync(
        OrganizationProfileCreateReceipt receipt,
        CancellationToken ct = default
    ) => await context.Set<OrganizationProfileCreateReceipt>().AddAsync(receipt, ct);
}
