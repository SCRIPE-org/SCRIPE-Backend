using System.Collections.Concurrent;
using Core.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Per-principal in-process and optional distributed lock helper ensuring 2FA TOTP replay and
/// backup-code verification + persistence cannot race under concurrent HTTP requests.
/// </summary>
internal static class TwoFactorAttemptLockHelper
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> LocalLocks = new(
        StringComparer.Ordinal
    );

    public static async Task<IAsyncDisposable> AcquireAsync(
        string scope,
        Guid principalId,
        IDistributedLock? distributedLock,
        CancellationToken ct
    )
    {
        var key = $"2fa:verify-lock:{scope}:{principalId:N}";
        var gate = LocalLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);

        IAsyncDisposable? distributedLease = null;
        try
        {
            if (distributedLock is not null)
            {
                distributedLease = await distributedLock.AcquireAsync(
                    key,
                    TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(5),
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

    private sealed class LockLease : IAsyncDisposable
    {
        private readonly SemaphoreSlim _gate;
        private readonly IAsyncDisposable? _distributedLease;
        private int _disposed;

        public LockLease(SemaphoreSlim gate, IAsyncDisposable? distributedLease)
        {
            _gate = gate;
            _distributedLease = distributedLease;
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try
            {
                if (_distributedLease is not null)
                {
                    await _distributedLease.DisposeAsync();
                }
            }
            finally
            {
                _gate.Release();
            }
        }
    }
}
