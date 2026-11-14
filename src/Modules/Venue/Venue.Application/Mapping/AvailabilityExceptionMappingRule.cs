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
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(AvailabilityExceptionResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No AvailabilityException mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
