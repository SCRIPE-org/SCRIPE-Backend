using Microsoft.EntityFrameworkCore;

namespace Core.Application.Idempotency;

/// <summary>
/// Resolves the scoped module <see cref="DbContext"/> for durable command receipt persistence.
/// Ensures that command executions and durable idempotency receipts share the same atomic database transaction.
/// </summary>
public interface IModuleDbContextResolver
{
    /// <summary>
    /// Resolves the scoped <see cref="DbContext"/> for the specified module name (e.g. "Compliance", "CRM").
    /// </summary>
    DbContext? ResolveContext(string moduleName);

    /// <summary>
    /// Resolves the scoped <see cref="DbContext"/> for a command based on its runtime type, explicit module name, or containing assembly.
    /// </summary>
    DbContext? ResolveContextForCommand(object command);

    /// <summary>
    /// Checks if a module has a registered receipt DbContext.
    /// </summary>
    bool HasReceiptContext(string moduleName);

    /// <summary>
    /// Returns all registered module receipt context mappings.
    /// </summary>
    IReadOnlyDictionary<string, Type> RegisteredContexts { get; }
}
