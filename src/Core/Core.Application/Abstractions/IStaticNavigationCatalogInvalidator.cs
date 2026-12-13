using Microsoft.Extensions.Primitives;

namespace Core.Application.Abstractions;

/// <summary>
/// Coordinates short-TTL in-memory invalidation for static navigation metadata
/// (enabled workspaces, active menu items, and tenant active-status checks).
/// </summary>
public interface IStaticNavigationCatalogInvalidator
{
    /// <summary>Gets an expiration token for enabled workspace catalog entries.</summary>
    IChangeToken GetWorkspacesChangeToken();

    /// <summary>Gets an expiration token for active menu item catalog entries.</summary>
    IChangeToken GetMenuItemsChangeToken();

    /// <summary>Gets an expiration token for cached tenant active-status entries.</summary>
    IChangeToken GetTenantActivityChangeToken();

    /// <summary>Evicts cached enabled workspace catalog entries.</summary>
    void InvalidateWorkspaces();

    /// <summary>Evicts cached active menu item catalog entries.</summary>
    void InvalidateMenuItems();

    /// <summary>Evicts cached tenant active-status entries.</summary>
    void InvalidateTenantActivity();

    /// <summary>
    /// Monotonic local invalidation version bumped whenever <see cref="InvalidateTenantActivity"/>
    /// is invoked so distributed cache keys can bypass stale entries immediately before prefix sweeps finish.
    /// </summary>
    long TenantActivityVersion => 0;

    /// <summary>
    /// Process-unique rotating token changed whenever <see cref="InvalidateTenantActivity"/> is invoked,
    /// preventing cross-replica integer version collisions in shared distributed caches.
    /// </summary>
    string TenantActivityStamp =>
        TenantActivityVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Thread-safe singleton implementation of <see cref="IStaticNavigationCatalogInvalidator"/>.
/// </summary>
public sealed class StaticNavigationCatalogInvalidator
    : IStaticNavigationCatalogInvalidator,
        IDisposable
{
    private readonly object _lock = new();
    private CancellationTokenSource _workspacesCts = new();
    private CancellationTokenSource _menuItemsCts = new();
    private CancellationTokenSource _tenantActivityCts = new();
    private long _tenantActivityVersion;
    private string _tenantActivityStamp = Guid.NewGuid().ToString("N")[..12];

    /// <inheritdoc />
    public IChangeToken GetWorkspacesChangeToken()
    {
        lock (_lock)
        {
            return new CancellationChangeToken(_workspacesCts.Token);
        }
    }

    /// <inheritdoc />
    public IChangeToken GetMenuItemsChangeToken()
    {
        lock (_lock)
        {
            return new CancellationChangeToken(_menuItemsCts.Token);
        }
    }

    /// <inheritdoc />
    public IChangeToken GetTenantActivityChangeToken()
    {
        lock (_lock)
        {
            return new CancellationChangeToken(_tenantActivityCts.Token);
        }
    }

    /// <inheritdoc />
    public void InvalidateWorkspaces() => RotateSource(ref _workspacesCts);

    /// <inheritdoc />
    public void InvalidateMenuItems() => RotateSource(ref _menuItemsCts);

    /// <inheritdoc />
    public long TenantActivityVersion => Interlocked.Read(ref _tenantActivityVersion);

    /// <inheritdoc />
    public string TenantActivityStamp => Volatile.Read(ref _tenantActivityStamp);

    /// <inheritdoc />
    public void InvalidateTenantActivity()
    {
        Interlocked.Increment(ref _tenantActivityVersion);
        Volatile.Write(ref _tenantActivityStamp, Guid.NewGuid().ToString("N")[..12]);
        RotateSource(ref _tenantActivityCts);
    }

    private void RotateSource(ref CancellationTokenSource source)
    {
        CancellationTokenSource old;
        lock (_lock)
        {
            old = source;
            source = new CancellationTokenSource();
        }

        // Intentionally avoid disposing `old`: unlinked, timer-free CancellationTokenSource
        // instances allocate no unmanaged wait handles unless WaitHandle is read, whereas
        // calling Dispose() races with concurrent MemoryCache callers invoking
        // RegisterChangeCallback on a recently issued token (ObjectDisposedException).
        old.Cancel();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _workspacesCts.Dispose();
            _menuItemsCts.Dispose();
            _tenantActivityCts.Dispose();
        }
    }
}
