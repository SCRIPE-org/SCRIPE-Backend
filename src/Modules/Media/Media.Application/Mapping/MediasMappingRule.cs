using AstraFlow.Mapper;
using Media.Application.DTOs;

namespace Media.Application.Mapping;

using Entity = Media.Domain.Entities.Medias;

/// <summary>
/// Explicit mapping rule for Medias entity DTOs.
/// </summary>
public sealed class MediasMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, MediasResponse>(),
        ObjectMappingPair.Create<Entity, MediasListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public MediasMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(MediasResponse))
        {
            return new MediasResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(MediasListResponse))
        {
            return new MediasListResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        throw new InvalidOperationException(
            $"No Medias mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
