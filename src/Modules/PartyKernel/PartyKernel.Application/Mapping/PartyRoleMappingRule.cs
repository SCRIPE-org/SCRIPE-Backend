using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.PartyRole;

/// <summary>
/// Explicit mapping rule for PartyRole entity DTOs.
/// </summary>
public sealed class PartyRoleMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, PartyRoleResponse>(),
        ObjectMappingPair.Create<Entity, PartyRoleListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public PartyRoleMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(PartyRoleListResponse))
        {
            return new PartyRoleListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.RoleType.ToString(),
                entity.ValidFrom,
                entity.ValidTo,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(PartyRoleResponse))
        {
            return new PartyRoleResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.RoleType.ToString(),
                entity.ValidFrom,
                entity.ValidTo,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No PartyRole mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
