using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;

namespace SportsCore.Application.Services;

/// <summary>
/// Resolves entity existence checks for SportsCore canonical taxonomy keys registered in
/// <see cref="SportsCoreEntityTypeCatalog"/>.
/// </summary>
public sealed class SportsCoreEntityExistenceChecker(ISportsCoreContract sportsContract)
    : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["sports-core.sport", "sports-core.discipline"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "sports-core.sport" => (await sportsContract.GetSportByIdAsync(entityId, ct))
                is { IsSuccess: true, Value: not null },
            "sports-core.discipline" => (await sportsContract.GetDisciplineByIdAsync(entityId, ct))
                is { IsSuccess: true, Value: not null },
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var found = new HashSet<Guid>();
        foreach (var id in entityIds)
        {
            if (await ExistsAsync(entityTypeKey, id, tenantId, ct))
            {
                found.Add(id);
            }
        }

        return found;
    }
}
