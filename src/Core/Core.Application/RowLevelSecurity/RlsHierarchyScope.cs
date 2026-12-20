namespace Core.Application.RowLevelSecurity;

/// <summary>
/// Ambient async-local scope carrying the verified set of accessible tenant identifiers
/// for hierarchical multi-tenant read operations (such as parent-to-descendant reporting).
/// </summary>
public static class RlsHierarchyScope
{
    private static readonly AsyncLocal<HierarchyFrame?> _current = new();

    /// <summary>
    /// Gets a value indicating whether an explicit hierarchy tenant list is active on the current async flow.
    /// </summary>
    public static bool IsActive => _current.Value is not null;

    /// <summary>
    /// Gets the normalized, sorted set of tenant identifiers permitted by the current hierarchy scope.
    /// </summary>
    public static IReadOnlyList<Guid> CurrentAllowedTenantIds =>
        _current.Value?.AllowedTenantIds ?? Array.Empty<Guid>();

    /// <summary>
    /// Begins a nested hierarchy read scope authorizing access to the supplied tenant identifiers.
    /// Disposing the returned handle restores the previous hierarchy scope.
    /// </summary>
    /// <param name="allowedTenantIds">The verified tenant identifiers accessible within this read scope.</param>
    /// <returns>An <see cref="IDisposable"/> handle restoring the previous scope on disposal.</returns>
    public static IDisposable Begin(IEnumerable<Guid> allowedTenantIds)
    {
        ArgumentNullException.ThrowIfNull(allowedTenantIds);

        var normalized = allowedTenantIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        var prior = _current.Value;
        _current.Value = new HierarchyFrame(normalized, prior);
        return new ScopeDisposable(prior);
    }

    private sealed record HierarchyFrame(
        IReadOnlyList<Guid> AllowedTenantIds,
        HierarchyFrame? Parent
    );

    private sealed class ScopeDisposable(HierarchyFrame? prior) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _current.Value = prior;
                _disposed = true;
            }
        }
    }
}
