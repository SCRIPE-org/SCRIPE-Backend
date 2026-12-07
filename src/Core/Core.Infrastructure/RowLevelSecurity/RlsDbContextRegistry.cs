using System.Collections.Concurrent;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Marker registration linking a logical module name to its base EF Core <see cref="Microsoft.EntityFrameworkCore.DbContext"/> type
/// for Row-Level Security (RLS) policy provisioning and live verification.
/// </summary>
/// <param name="ModuleName">Canonical module name (for example, <c>Core</c>, <c>Identity</c>, <c>CRM</c>).</param>
/// <param name="ContextType">The module's base <see cref="Microsoft.EntityFrameworkCore.DbContext"/> CLR type.</param>
public sealed record RlsDbContextRegistration(string ModuleName, Type ContextType);

/// <summary>
/// Aggregates all registered module <see cref="Microsoft.EntityFrameworkCore.DbContext"/> types
/// participating in multi-database Row-Level Security provisioning and verification.
/// </summary>
public sealed class RlsDbContextRegistry
{
    private readonly ConcurrentDictionary<string, Type> _contexts = new(
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsDbContextRegistry"/> class from DI registrations.
    /// </summary>
    /// <param name="registrations">All module DbContext registrations discovered in DI.</param>
    public RlsDbContextRegistry(IEnumerable<RlsDbContextRegistration> registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);

        foreach (var reg in registrations)
        {
            if (!string.IsNullOrWhiteSpace(reg.ModuleName) && reg.ContextType is not null)
            {
                _contexts[reg.ModuleName] = reg.ContextType;
            }
        }
    }

    /// <summary>
    /// Gets all registered module DbContext mappings ordered deterministically by module name
    /// (with <c>Core</c> first).
    /// </summary>
    public IReadOnlyList<RlsDbContextRegistration> GetAll() =>
        _contexts
            .Select(kvp => new RlsDbContextRegistration(kvp.Key, kvp.Value))
            .OrderBy(r => string.Equals(r.ModuleName, "Core", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(r => r.ModuleName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Returns either the single requested module registration or all registered modules when
    /// <paramref name="moduleName"/> is null or whitespace.
    /// </summary>
    /// <param name="moduleName">Optional module filter.</param>
    /// <returns>Matching registrations.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a specific module name is not registered.</exception>
    public IReadOnlyList<RlsDbContextRegistration> ResolveTargets(string? moduleName)
    {
        if (string.IsNullOrWhiteSpace(moduleName))
        {
            return GetAll();
        }

        if (_contexts.TryGetValue(moduleName.Trim(), out var contextType))
        {
            var canonicalName = _contexts.Keys.First(k =>
                string.Equals(k, moduleName.Trim(), StringComparison.OrdinalIgnoreCase)
            );
            return [new RlsDbContextRegistration(canonicalName, contextType)];
        }

        var available = string.Join(", ", _contexts.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
        throw new InvalidOperationException(
            $"Module '{moduleName}' is not registered for RLS management. Available modules: {available}."
        );
    }
}
