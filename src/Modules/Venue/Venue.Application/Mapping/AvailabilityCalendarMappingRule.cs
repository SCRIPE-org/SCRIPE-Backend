using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.AvailabilityCalendar;

/// <summary>Explicit mapping rule for AvailabilityCalendar entity DTOs.</summary>
/// <summary>
/// Represents the AvailabilityCalendarMappingRule type.
/// </summary>
public sealed class AvailabilityCalendarMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, AvailabilityCalendarResponse>(),
        ObjectMappingPair.Create<Entity, AvailabilityCalendarListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public AvailabilityCalendarMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(AvailabilityCalendarListResponse))
        {
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(AvailabilityCalendarResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No AvailabilityCalendar mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
