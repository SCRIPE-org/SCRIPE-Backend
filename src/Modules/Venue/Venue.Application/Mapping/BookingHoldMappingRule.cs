using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.BookingHold;

/// <summary>Explicit mapping rule for BookingHold entity DTOs.</summary>
/// <summary>
/// Represents the BookingHoldMappingRule type.
/// </summary>
public sealed class BookingHoldMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, BookingHoldResponse>(),
        ObjectMappingPair.Create<Entity, BookingHoldListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public BookingHoldMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(BookingHoldListResponse))
        {
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(BookingHoldResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No BookingHold mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
