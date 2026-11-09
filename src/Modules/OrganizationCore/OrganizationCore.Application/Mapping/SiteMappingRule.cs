using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.Site;

/// <summary>
/// Explicit mapping rule for Site entity DTOs.
/// </summary>
public sealed class SiteMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, SiteResponse>(),
        ObjectMappingPair.Create<Entity, SiteListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public SiteMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(SiteListResponse))
        {
            return new SiteListResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.Address,
                entity.TimeZone
            );
        }

        if (destinationType == typeof(SiteResponse))
        {
            return new SiteResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                _ids.Encrypt(entity.BranchId),
                entity.Address,
                entity.TimeZone,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Site mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
