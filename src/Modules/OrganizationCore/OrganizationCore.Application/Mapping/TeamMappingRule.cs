using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.Team;

/// <summary>
/// Explicit mapping rule for Team entity DTOs.
/// </summary>
public sealed class TeamMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, TeamResponse>(),
        ObjectMappingPair.Create<Entity, TeamListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public TeamMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(TeamListResponse))
        {
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(TeamResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No Team mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
