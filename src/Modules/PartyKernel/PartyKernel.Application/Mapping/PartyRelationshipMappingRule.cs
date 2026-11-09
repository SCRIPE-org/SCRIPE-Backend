using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.PartyRelationship;

/// <summary>
/// Explicit mapping rule for PartyRelationship entity DTOs.
/// </summary>
public sealed class PartyRelationshipMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, PartyRelationshipResponse>(),
        ObjectMappingPair.Create<Entity, PartyRelationshipListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public PartyRelationshipMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(PartyRelationshipListResponse))
        {
            return new PartyRelationshipListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.SourcePartyId),
                _ids.Encrypt(entity.TargetPartyId),
                entity.RelationshipType.ToString(),
                entity.ValidFrom,
                entity.ValidTo,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(PartyRelationshipResponse))
        {
            return new PartyRelationshipResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.SourcePartyId),
                _ids.Encrypt(entity.TargetPartyId),
                entity.RelationshipType.ToString(),
                entity.ValidFrom,
                entity.ValidTo,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No PartyRelationship mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
