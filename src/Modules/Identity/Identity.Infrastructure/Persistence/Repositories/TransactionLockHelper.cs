using System.Collections.Concurrent;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// In-process synchronization gate helper paired with database transaction-scoped locks
/// across <see cref="TenantRepository"/> and <see cref="TenantMenuOverrideRepository"/>.
/// </summary>
internal static class TransactionLockHelper
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> LocalGates = new(
        StringComparer.Ordinal
    );

    public static string BuildMenuHierarchyLockKey(Guid? tenantId, Guid? adminId) =>
        tenantId.HasValue ? $"menu-hierarchy:tenant:{tenantId.Value:N}"
        : adminId.HasValue ? $"menu-hierarchy:platform-user:{adminId.Value:N}"
        : "menu-hierarchy:platform-global";

    public static async Task<IAsyncDisposable> AcquireLocalGateAsync(
        string lockKey,
        CancellationToken ct
    )
    {
        var gate = LocalGates.GetOrAdd(lockKey, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        return new LocalGateLease(gate);
    }

    private sealed class LocalGateLease(SemaphoreSlim gate) : IAsyncDisposable
    {
        private int _disposed;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                gate.Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
