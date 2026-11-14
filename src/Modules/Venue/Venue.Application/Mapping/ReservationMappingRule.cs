using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.Reservation;

/// <summary>Explicit mapping rule for Reservation entity DTOs.</summary>
/// <summary>
/// Represents the ReservationMappingRule type.
/// </summary>
public sealed class ReservationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, ReservationResponse>(),
        ObjectMappingPair.Create<Entity, ReservationListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public ReservationMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(ReservationListResponse))
            return entity.ToListResponse(_ids);

        if (destinationType == typeof(ReservationResponse))
            return entity.ToResponse(_ids);

        throw new InvalidOperationException(
            $"No Reservation mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
