using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Tenant-local quota accounting. The first writer seeds from current active Contact roots; subsequent
/// row changes participate in the same SaveChanges transaction as the root mutation. Revision is an
/// EF optimistic concurrency token, so competing writers cannot consume one slot twice.
/// </summary>
public sealed class ContactTenantUsageStore(
    ContactsDbContext db,
    ICurrentUser currentUser,
    IContactsUnitOfWork unitOfWork
) : IContactTenantUsageStore
{
    private ContactTenantUsage? _trackedUsage;

    public async Task<bool> TryReserveAsync(
        Guid tenantId,
        int maximum,
        CancellationToken ct = default
    )
    {
        var usage = await GetOrInitializeAsync(tenantId, ct);
        return usage.TryReserve(maximum);
    }

    public async Task ReleaseAsync(Guid tenantId, CancellationToken ct = default)
    {
        var usage = await GetOrInitializeAsync(tenantId, ct);
        usage.Release();
    }

    private async Task<ContactTenantUsage> GetOrInitializeAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || currentUser.TenantId != tenantId)
        {
            throw new InvalidOperationException(
                "Contact usage can only be accessed for the current tenant."
            );
        }

        if (_trackedUsage is not null)
        {
            if (_trackedUsage.TenantId != tenantId)
            {
                throw new InvalidOperationException(
                    "A Contact usage store scope cannot change tenants."
                );
            }

            return _trackedUsage;
        }

        var usageSet = db.Set<ContactTenantUsage>();
        var usage = await usageSet.FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (usage is not null)
        {
            return _trackedUsage = usage;
        }

        var activeContactCount = await db.Contacts.CountAsync(
            x => x.TenantId == tenantId && !x.IsDeleted,
            ct
        );
        var initial = ContactTenantUsage.Initialize(tenantId, activeContactCount);
        await usageSet.AddAsync(initial, ct);

        try
        {
            // Initialization commits only the baseline. The caller's increment/release is still
            // staged and is committed atomically with the Contact mutation in its later SaveChanges.
            await unitOfWork.SaveChangesAsync(ct);
            return _trackedUsage = initial;
        }
        catch (DbUpdateException)
        {
            // Another request may have initialized the unique tenant row after our initial read.
            // Adopt only a row that now exists; otherwise preserve the original provider failure.
            db.Entry(initial).State = EntityState.Detached;
            var concurrent = await usageSet.FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
            if (concurrent is null)
            {
                throw;
            }

            return _trackedUsage = concurrent;
        }
    }
}
