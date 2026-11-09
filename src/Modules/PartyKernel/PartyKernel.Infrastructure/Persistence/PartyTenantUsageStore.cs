using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// Tenant-local quota accounting. The first writer seeds from current active Party roots; subsequent
/// row changes participate in the same SaveChanges transaction as the root mutation. Revision is an
/// EF optimistic concurrency token, so competing writers cannot consume one slot twice.
/// </summary>
public sealed class PartyTenantUsageStore(
    PartyKernelDbContext db,
    ICurrentUser currentUser,
    IPartyKernelUnitOfWork unitOfWork
) : IPartyTenantUsageStore
{
    private PartyTenantUsage? _trackedUsage;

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

    private async Task<PartyTenantUsage> GetOrInitializeAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || currentUser.TenantId != tenantId)
        {
            throw new InvalidOperationException(
                "Party usage can only be accessed for the current tenant."
            );
        }

        if (_trackedUsage is not null)
        {
            if (_trackedUsage.TenantId != tenantId)
            {
                throw new InvalidOperationException(
                    "A Party usage store scope cannot change tenants."
                );
            }

            return _trackedUsage;
        }

        var usageSet = db.Set<PartyTenantUsage>();
        var usage = await usageSet.FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (usage is not null)
        {
            return _trackedUsage = usage;
        }

        var activePartyCount = await db.Parties.CountAsync(
            x => x.TenantId == tenantId && !x.IsDeleted,
            ct
        );
        var initial = PartyTenantUsage.Initialize(tenantId, activePartyCount);
        await usageSet.AddAsync(initial, ct);

        try
        {
            // Initialization commits only the baseline. The caller's increment/release is still
            // staged and is committed atomically with the Party mutation in its later SaveChanges.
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
