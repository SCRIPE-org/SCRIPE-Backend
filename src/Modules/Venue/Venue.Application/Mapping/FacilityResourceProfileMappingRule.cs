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
        {
            var op = MapOperatingPolicy(entity);
            return new FacilityResourceProfileListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.FacilityId),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.ResourceKindCode,
                op,
                entity.UsageTypes.Select(u => new UsageTypeInput(u.Code, u.Label)).ToList()
            );
        }

        if (destinationType == typeof(FacilityResourceProfileResponse))
        {
            var op = MapOperatingPolicy(entity);

            return new FacilityResourceProfileResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.FacilityId),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.ResourceKindCode,
                op,
                entity.UsageTypes.Select(u => new UsageTypeInput(u.Code, u.Label)).ToList(),
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.RowVersion
            );
        }

        throw new InvalidOperationException(
            $"No FacilityResourceProfile mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }

    private static OperatingPolicyResponse? MapOperatingPolicy(Entity entity) =>
        entity.OperatingPolicy is null
            ? null
            : new OperatingPolicyResponse(
                entity.OperatingPolicy.TimeZoneId,
                entity.OperatingPolicy.Days,
                entity.OperatingPolicy.OpensAt,
                entity.OperatingPolicy.ClosesAt,
                entity.OperatingPolicy.SetupBufferMinutes,
                entity.OperatingPolicy.CleanupBufferMinutes
            );
}
