using Core.Application.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Database;

/// <summary>
/// Scoped resolver that looks up the exact scoped module DbContext instance for a given module name or command.
/// </summary>
public sealed class ModuleDbContextResolver : IModuleDbContextResolver
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ModuleReceiptContextRegistry _registry;
    private readonly ILogger<ModuleDbContextResolver>? _logger;

    public ModuleDbContextResolver(
        IServiceProvider serviceProvider,
        ModuleReceiptContextRegistry registry,
        ILogger<ModuleDbContextResolver>? logger = null
    )
    {
        _serviceProvider = serviceProvider;
        _registry = registry;
        _logger = logger;
    }

    /// <summary>
    /// Resolves the scoped DbContext instance for the specified module name.
    /// </summary>
    public DbContext? ResolveContext(string moduleName)
    {
        if (string.IsNullOrWhiteSpace(moduleName))
            return null;

        if (_registry.TryGetContextType(moduleName, out var contextType))
        {
            var ctx = _serviceProvider.GetService(contextType) as DbContext;
            if (ctx is null)
            {
                _logger?.LogDebug(
                    "Module receipt context type {ContextType} for module {Module} was not found in scoped services.",
                    contextType.Name,
                    moduleName
                );
            }
            return ctx;
        }

        return null;
    }

    /// <summary>
    /// Resolves the scoped DbContext instance for a command by inferring its owning module from the command type or assembly.
    /// </summary>
    public DbContext? ResolveContextForCommand(object command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var commandType = command.GetType();

        // 1. Infer from assembly name (e.g. "Compliance.Application" -> "Compliance")
        var assemblyName = commandType.Assembly.GetName().Name ?? string.Empty;
        var inferredModule = assemblyName.Split('.')[0];
        if (!string.IsNullOrEmpty(inferredModule))
        {
            var ctx = ResolveContext(inferredModule);
            if (ctx is not null)
                return ctx;
        }

        // 2. Fallback: check namespace segments
        var ns = commandType.Namespace ?? string.Empty;
        var nsParts = ns.Split('.');
        foreach (var part in nsParts)
        {
            if (_registry.TryGetContextType(part, out _))
            {
                var ctx = ResolveContext(part);
                if (ctx is not null)
                    return ctx;
            }
        }

        return null;
    }

    /// <summary>
    /// Checks whether a module has registered a receipt DbContext.
    /// </summary>
    public bool HasReceiptContext(string moduleName) =>
        _registry.TryGetContextType(moduleName, out _);

    /// <summary>
    /// Read-only snapshot of registered module names and their DbContext CLR types.
    /// </summary>
    public IReadOnlyDictionary<string, Type> RegisteredContexts => _registry.RegisteredContexts;
}
