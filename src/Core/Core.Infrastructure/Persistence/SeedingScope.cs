namespace Core.Infrastructure.Persistence;

/// <summary>
/// Ambient execution context that indicates database seeding is currently active.
/// When active, interceptors such as <see cref="AuditableEntityInterceptor"/> and
/// base database context methods suppress outbox event generation and audit log persistence
/// to prevent log flooding and constraint collisions during startup and dev seeding.
/// </summary>
public static class SeedingScope
{
    private static readonly AsyncLocal<bool> _isActive = new();

    /// <summary>
    /// Gets a value indicating whether database seeding is currently active on the current async execution context.
    /// </summary>
    public static bool IsActive => _isActive.Value;

    /// <summary>
    /// Begins a new seeding scope. Disposing the returned object restores the previous state.
    /// </summary>
    public static IDisposable Begin()
    {
        var prior = _isActive.Value;
        _isActive.Value = true;
        return new ScopeDisposable(prior);
    }

    private sealed class ScopeDisposable : IDisposable
    {
        private readonly bool _prior;
        private bool _disposed;

        public ScopeDisposable(bool prior)
        {
            _prior = prior;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _isActive.Value = _prior;
                _disposed = true;
            }
        }
    }
}
