using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.LegalEntity;

/// <summary>
/// Explicit mapping rule for LegalEntity entity DTOs.
/// </summary>
public sealed class LegalEntityMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, LegalEntityResponse>(),
        ObjectMappingPair.Create<Entity, LegalEntityListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public LegalEntityMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(LegalEntityListResponse))
        {
            return new LegalEntityListResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.RegistrationNumber,
                entity.Country,
                entity.DefaultTimeZone
            );
        }

        if (destinationType == typeof(LegalEntityResponse))
        {
            return new LegalEntityResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.RegistrationNumber,
                entity.Country,
                entity.DefaultTimeZone,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No LegalEntity mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
