using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.VenueProfile;

/// <summary>
/// Explicit mapping rule for VenueProfile entity DTOs.
/// </summary>
public sealed class VenueProfileMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, VenueProfileResponse>(),
        ObjectMappingPair.Create<Entity, VenueProfileListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public VenueProfileMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(VenueProfileResponse))
        {
            return new VenueProfileResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.SiteId),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt,
                null,
                entity.EnableGuestExperience,
                entity.ExposeCancellationToGuests,
                entity.RowVersion
            );
        }

        if (destinationType == typeof(VenueProfileListResponse))
        {
            return new VenueProfileListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.SiteId),
                entity.Code,
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt,
                null,
                entity.EnableGuestExperience,
                entity.ExposeCancellationToGuests,
                entity.RowVersion
            );
        }

        throw new InvalidOperationException(
            $"No VenueProfile mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
