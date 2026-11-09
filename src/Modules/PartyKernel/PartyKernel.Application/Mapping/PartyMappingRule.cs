using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.Party;

/// <summary>
/// Explicit mapping rule for Party entity DTOs.
/// </summary>
public sealed class PartyMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, PartyResponse>(),
        ObjectMappingPair.Create<Entity, PartyListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public PartyMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(PartyListResponse))
        {
            return new PartyListResponse(
                _ids.Encrypt(entity.Id),
                entity.Type.ToString(),
                entity.DisplayName,
                _ids.Encrypt(entity.LinkedAdminId),
                _ids.Encrypt(entity.LinkedUserId),
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(PartyResponse))
        {
            return new PartyResponse(
                _ids.Encrypt(entity.Id),
                entity.Type.ToString(),
                entity.DisplayName,
                _ids.Encrypt(entity.LinkedAdminId),
                _ids.Encrypt(entity.LinkedUserId),
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Party mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
