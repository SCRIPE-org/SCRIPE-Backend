using Core.Infrastructure.Database;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Marker registration that records a module's DbContext type for outbox processing.
/// Each module registers one of these at startup via <see cref="OutboxContextRegistryExtensions.AddOutboxProcessing{TContext}"/>.
/// </summary>
/// <param name="ContextType">The concrete BaseDbContext-derived type for the module</param>
/// <summary>
/// Represents the OutboxContextRegistration type.
/// </summary>
public record OutboxContextRegistration(Type ContextType);

/// <summary>
/// Aggregates all <see cref="OutboxContextRegistration"/> entries to provide
/// a list of module DbContext types that have outbox processing enabled.
/// Used by <see cref="OutboxProcessorJob"/> and <see cref="OutboxCleanupJob"/>
/// to iterate all module databases.
/// </summary>
public class OutboxContextRegistry
{
    private readonly IReadOnlyList<Type> _contextTypes;

    public OutboxContextRegistry(IEnumerable<OutboxContextRegistration> registrations)
    {
        _contextTypes = registrations
            .Select(r => r.ContextType)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// All registered module DbContext types that participate in outbox processing.
    /// </summary>
    public IReadOnlyList<Type> ContextTypes => _contextTypes;
}
