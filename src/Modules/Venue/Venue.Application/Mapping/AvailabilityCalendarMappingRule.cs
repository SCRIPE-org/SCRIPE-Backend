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
            return new AvailabilityCalendarListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ResourceId),
                entity.TimeZoneId,
                entity.EffectiveFrom,
                entity.EffectiveTo,
                entity.Status,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(AvailabilityCalendarResponse))
        {
            var windows = entity
                .Windows.OrderBy(w => w.DayOfWeek)
                .ThenBy(w => w.StartLocal)
                .Select(w => new AvailabilityWindowResponse(
                    _ids.Encrypt(w.Id),
                    w.DayOfWeek,
                    w.StartLocal,
                    w.EndLocal,
                    w.CapacityOverride
                ))
                .ToList();

            return new AvailabilityCalendarResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ResourceId),
                entity.TimeZoneId,
                entity.EffectiveFrom,
                entity.EffectiveTo,
                entity.Status,
                windows,
                entity.Version,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No AvailabilityCalendar mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
