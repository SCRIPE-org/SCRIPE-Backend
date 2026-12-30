using Microsoft.Extensions.Logging;

namespace Core.Application.Abstractions;

/// <summary>Count tenant API keys without exposing credentials or owner metadata.</summary>
public interface IActiveApiKeyCountReader
{
    Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct);
}

/// <summary>Count active tenant PATs across owners, independently of account pagination.</summary>
public interface IActivePersonalTokenCountReader
{
    Task<int> CountActiveAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct);
}

/// <summary>
/// Read standing credential usage at one expiry boundary. This is a preflight read,
/// not a reservation. A split host missing either source cannot certify a finite allowance.
/// </summary>
public sealed class TenantCredentialUsage(
    ICurrentUser currentUser,
    IActiveApiKeyCountReader? keys = null,
    IActivePersonalTokenCountReader? tokens = null,
    IDistributedLock? locks = null,
    ILogger<TenantCredentialUsage>? logger = null
)
{
    public async Task<int?> ReadAsync(Guid tenantId, DateTime nowUtc, CancellationToken ct)
    {
        if (
            tenantId == Guid.Empty
            || currentUser.TenantId != tenantId
            || keys is null
            || tokens is null
        )
            return null;

        var keyCount = await keys.CountActiveAsync(tenantId, nowUtc, ct);
        var tokenCount = await tokens.CountActiveAsync(tenantId, nowUtc, ct);
        if (keyCount < 0 || tokenCount < 0)
            return null;

        return (int)Math.Min(int.MaxValue, (long)keyCount + tokenCount);
    }

    internal async Task<IAsyncDisposable?> AcquireAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || tenantId != currentUser.TenantId || locks is null)
            return null;

        try
        {
            var handle = await locks.AcquireAsync(
                $"credentials:issue:{tenantId:N}",
                TimeSpan.FromMinutes(2),
                TimeSpan.FromSeconds(5),
                ct
            );
            return handle is null ? null : new Lease(handle, logger);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            logger?.LogWarning("Credential admission lock unavailable.");
            return null;
        }
    }

    private sealed class Lease(IAsyncDisposable handle, ILogger<TenantCredentialUsage>? logger)
        : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await handle.DisposeAsync();
            }
            catch (Exception)
            {
                // Losing the only issuance response can trigger a second create. The provider
                // expires unreleased leases. Do not include its payload in a diagnostic.
                logger?.LogWarning("Credential admission lock release failed. Awaiting expiry.");
            }
        }
    }
}
