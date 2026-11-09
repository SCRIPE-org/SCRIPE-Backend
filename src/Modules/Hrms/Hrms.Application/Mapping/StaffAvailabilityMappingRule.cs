using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.StaffAvailability;

/// <summary>
/// Explicit mapping rule for StaffAvailability entity DTOs.
/// </summary>
public sealed class StaffAvailabilityMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, StaffAvailabilityResponse>(),
        ObjectMappingPair.Create<Entity, StaffAvailabilityListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public StaffAvailabilityMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(StaffAvailabilityListResponse))
        {
            return new StaffAvailabilityListResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.DayOfWeek,
                entity.StartTime,
                entity.EndTime,
                entity.IsAvailable
            );
        }

        if (destinationType == typeof(StaffAvailabilityResponse))
        {
            return new StaffAvailabilityResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.DayOfWeek,
                entity.StartTime,
                entity.EndTime,
                entity.IsAvailable,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No StaffAvailability mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
