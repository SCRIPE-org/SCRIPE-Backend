using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.BookingRequest;

/// <summary>Explicit mapping rule for BookingRequest entity DTOs.</summary>
/// <summary>
/// Represents the BookingRequestMappingRule type.
/// </summary>
public sealed class BookingRequestMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, BookingRequestResponse>(),
        ObjectMappingPair.Create<Entity, BookingRequestListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public BookingRequestMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(BookingRequestListResponse))
        {
            return new BookingRequestListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ReservationId),
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(BookingRequestResponse))
        {
            return new BookingRequestResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ReservationId),
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No BookingRequest mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
