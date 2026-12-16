using System.Collections.Concurrent;
using Core.Application.Abstractions;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Serializes per-tenant dashboard preset quota checks and insertions across both in-process
/// concurrent requests and distributed nodes so concurrent saves cannot exceed <c>MaxSaved</c>.
/// </summary>
internal static class DashboardPresetQuotaLockHelper
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> LocalLocks = new();
    internal static readonly TimeSpan LeaseExpiry = TimeSpan.FromMinutes(10);
    internal static readonly TimeSpan CriticalSectionTimeout = TimeSpan.FromSeconds(60);

    public static async Task<IAsyncDisposable> AcquireAsync(
        Guid tenantId,
        IDistributedLock? distributedLock,
        CancellationToken ct
    )
    {
        var gate = LocalLocks.GetOrAdd(tenantId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);

        IAsyncDisposable? distributedLease = null;
        try
        {
            if (distributedLock is not null)
            {
                distributedLease = await distributedLock.AcquireAsync(
                    $"dashboard-preset:quota-lock:{tenantId:N}",
                    LeaseExpiry,
                    TimeSpan.FromSeconds(10),
                    ct
                );
            }

            return new LockLease(gate, distributedLease);
        }
        catch
        {
            if (distributedLease is not null)
            {
                await distributedLease.DisposeAsync();
            }

            gate.Release();
            throw;
        }
    }

    private sealed class LockLease(SemaphoreSlim gate, IAsyncDisposable? distributedLease)
        : IAsyncDisposable
    {
        private int _disposed;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try
            {
                if (distributedLease is not null)
                {
                    await distributedLease.DisposeAsync();
                }
            }
            finally
            {
                gate.Release();
            }
        }
    }
}
