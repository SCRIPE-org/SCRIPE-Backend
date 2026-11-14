using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.FacilityResourceProfile;

/// <summary>Explicit mapping rule for FacilityResourceProfile entity DTOs.</summary>
/// <summary>
/// Represents the FacilityResourceProfileMappingRule type.
/// </summary>
public sealed class FacilityResourceProfileMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, FacilityResourceProfileResponse>(),
        ObjectMappingPair.Create<Entity, FacilityResourceProfileListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public FacilityResourceProfileMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(FacilityResourceProfileListResponse))
            return entity.ToListResponse(_ids);

        if (destinationType == typeof(FacilityResourceProfileResponse))
            return entity.ToResponse(_ids);

        throw new InvalidOperationException(
            $"No FacilityResourceProfile mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
