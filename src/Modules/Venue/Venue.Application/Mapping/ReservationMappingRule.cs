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
        {
            return new ReservationListResponse(
                _ids.Encrypt(entity.Id),
                entity.ReservationNumber,
                entity.Status,
                _ids.Encrypt(entity.ResourceId),
                entity.RequestedStartUtc,
                entity.RequestedEndUtc,
                entity.Quantity,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(ReservationResponse))
        {
            return new ReservationResponse(
                _ids.Encrypt(entity.Id),
                entity.ReservationNumber,
                entity.Status,
                _ids.Encrypt(entity.ResourceId),
                entity.RequestedStartUtc,
                entity.RequestedEndUtc,
                entity.Quantity,
                _ids.Encrypt(entity.CustomerPartyId),
                _ids.Encrypt(entity.BookerPartyId),
                _ids.Encrypt(entity.PayerPartyId),
                entity.PriceSnapshotId.HasValue ? _ids.Encrypt(entity.PriceSnapshotId.Value) : null,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Reservation mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
