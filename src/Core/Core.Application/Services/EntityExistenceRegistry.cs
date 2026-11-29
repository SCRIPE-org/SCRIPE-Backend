using Core.Application.Abstractions;

namespace Core.Application.Services;

/// <summary>
/// Dispatches to whichever <see cref="IEntityExistenceChecker"/> declares it handles
/// the requested key. Scoped -- resolves the full set of DI-registered checkers fresh
/// per request, same lifetime as the DbContexts those checkers depend on.
/// </summary>
public sealed class EntityExistenceRegistry : IEntityExistenceRegistry
{
    private readonly IEnumerable<IEntityExistenceChecker> _checkers;

    public EntityExistenceRegistry(IEnumerable<IEntityExistenceChecker> checkers)
    {
        _checkers = checkers;
    }

    public bool CanAnswerFor(string entityTypeKey) =>
        !string.IsNullOrWhiteSpace(entityTypeKey)
        && _checkers.Any(c =>
            c.HandledKeys.Contains(entityTypeKey, StringComparer.OrdinalIgnoreCase)
        );

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityId == Guid.Empty)
            return false;

        var checker = _checkers.FirstOrDefault(c =>
            c.HandledKeys.Contains(entityTypeKey, StringComparer.OrdinalIgnoreCase)
        );

        return checker is not null
            && await checker.ExistsAsync(entityTypeKey, entityId, tenantId, ct);
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityIds.Count == 0)
            return new HashSet<Guid>();

        var checker = _checkers.FirstOrDefault(c =>
            c.HandledKeys.Contains(entityTypeKey, StringComparer.OrdinalIgnoreCase)
        );

        return checker is null
            ? new HashSet<Guid>()
            : await checker.ExistsBatchAsync(entityTypeKey, entityIds, tenantId, ct);
    }
}
