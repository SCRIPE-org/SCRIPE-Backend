using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.AvailabilityException;

/// <summary>Explicit mapping rule for AvailabilityException entity DTOs.</summary>
/// <summary>
/// Represents the AvailabilityExceptionMappingRule type.
/// </summary>
public sealed class AvailabilityExceptionMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, AvailabilityExceptionResponse>(),
        ObjectMappingPair.Create<Entity, AvailabilityExceptionListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public AvailabilityExceptionMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(AvailabilityExceptionListResponse))
        {
            return new AvailabilityExceptionListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ResourceId),
                entity.StartUtc,
                entity.EndUtc,
                entity.Mode,
                entity.Priority,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(AvailabilityExceptionResponse))
        {
            return new AvailabilityExceptionResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.ResourceId),
                entity.StartUtc,
                entity.EndUtc,
                entity.TimeZoneId,
                entity.Mode,
                entity.Reason,
                entity.Priority,
                entity.Source,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No AvailabilityException mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
