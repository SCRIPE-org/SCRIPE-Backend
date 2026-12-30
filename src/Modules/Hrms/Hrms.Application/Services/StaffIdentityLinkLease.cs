using Core.Application.Abstractions;
using Hrms.Application.Abstractions;

namespace Hrms.Application.Services;

/// <summary>
/// Coordinates staff link writers through the configured lock provider. The lease is held
/// through the enclosing idempotency transaction when one exists. It is not a storage
/// constraint, so readers must still reject historical or concurrent duplicate links.
/// </summary>
internal sealed class StaffIdentityLinkLease(IDistributedLock? locks, IHrmsUnitOfWork unitOfWork)
    : IAsyncDisposable
{
    private readonly List<IAsyncDisposable> _owned = [];

    public async Task<bool> TryAcquireAsync(
        Guid tenantId,
        Guid? previousId,
        Guid? nextId,
        CancellationToken ct
    )
    {
        foreach (
            var id in new[] { previousId, nextId }
                .OfType<Guid>()
                .Where(id => id != Guid.Empty)
                .Distinct()
                .Order()
        )
        {
            if (locks is null || tenantId == Guid.Empty)
                return false;

            var handle = await locks.TryAcquireAsync(
                $"hrms:staff-link:{tenantId:N}:{id:N}",
                TimeSpan.FromMinutes(2),
                ct
            );
            if (handle is null)
                return false;

            _owned.Add(handle);
            if (unitOfWork.HasActiveTransaction)
            {
                if (!unitOfWork.TryDeferDisposalUntilTransactionEnd(handle))
                    return false;
                _owned.RemoveAt(_owned.Count - 1);
            }
        }
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        for (var i = _owned.Count - 1; i >= 0; i--)
            await _owned[i].DisposeAsync();
        _owned.Clear();
    }
}
