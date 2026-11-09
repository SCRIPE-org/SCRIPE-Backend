using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Core.Infrastructure.Database;

/// <summary>
/// Registration record for a module's receipt DbContext.
/// </summary>
public sealed record ModuleReceiptRegistration(string ModuleName, Type ContextType);

/// <summary>
/// Thread-safe registry mapping logical module names to their DbContext CLR types for durable receipt persistence.
/// </summary>
public sealed class ModuleReceiptContextRegistry
{
    private readonly ConcurrentDictionary<string, Type> _contexts = new(
        StringComparer.OrdinalIgnoreCase
    );

    public ModuleReceiptContextRegistry() { }

    public ModuleReceiptContextRegistry(IEnumerable<ModuleReceiptRegistration> registrations)
    {
        if (registrations is not null)
        {
            foreach (var reg in registrations)
            {
                _contexts[reg.ModuleName] = reg.ContextType;
            }
        }
    }

    /// <summary>
    /// Registers a module's DbContext type for idempotency receipt storage.
    /// </summary>
    public void Register(string moduleName, Type contextType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentNullException.ThrowIfNull(contextType);
        _contexts[moduleName] = contextType;
    }

    /// <summary>
    /// Attempts to retrieve the registered DbContext type for the specified module.
    /// </summary>
    public bool TryGetContextType(string moduleName, [NotNullWhen(true)] out Type? contextType) =>
        _contexts.TryGetValue(moduleName, out contextType);

    /// <summary>
    /// Read-only snapshot of all registered contexts.
    /// </summary>
    public IReadOnlyDictionary<string, Type> RegisteredContexts => _contexts;
}
