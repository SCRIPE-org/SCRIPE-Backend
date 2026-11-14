using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.Facility;

/// <summary>Explicit mapping rule for Facility entity DTOs.</summary>
/// <summary>
/// Represents the FacilityMappingRule type.
/// </summary>
public sealed class FacilityMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, FacilityResponse>(),
        ObjectMappingPair.Create<Entity, FacilityListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public FacilityMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(FacilityListResponse))
        {
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(FacilityResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No Facility mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
