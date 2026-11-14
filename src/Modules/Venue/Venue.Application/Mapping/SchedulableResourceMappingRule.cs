using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>Explicit mapping rule for SchedulableResource entity DTOs.</summary>
/// <summary>
/// Represents the SchedulableResourceMappingRule type.
/// </summary>
public sealed class SchedulableResourceMappingRule : IDeclaredObjectMappingRule
{

    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, SchedulableResourceResponse>(),
        ObjectMappingPair.Create<Entity, SchedulableResourceListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public SchedulableResourceMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(SchedulableResourceListResponse))
            return entity.ToListResponse(_ids);

        if (destinationType == typeof(SchedulableResourceResponse))
            return entity.ToResponse(_ids);

        throw new InvalidOperationException(
            $"No SchedulableResource mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
