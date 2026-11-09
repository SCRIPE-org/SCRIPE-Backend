using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.BusinessUnit;

/// <summary>
/// Explicit mapping rule for BusinessUnit entity DTOs.
/// </summary>
public sealed class BusinessUnitMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, BusinessUnitResponse>(),
        ObjectMappingPair.Create<Entity, BusinessUnitListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public BusinessUnitMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(BusinessUnitListResponse))
        {
            return new BusinessUnitListResponse(_ids.Encrypt(entity.Id), entity.Name);
        }

        if (destinationType == typeof(BusinessUnitResponse))
        {
            return new BusinessUnitResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                _ids.Encrypt(entity.LegalEntityId),
                entity.ParentBusinessUnitId.HasValue
                    ? _ids.Encrypt(entity.ParentBusinessUnitId.Value)
                    : null,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No BusinessUnit mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
