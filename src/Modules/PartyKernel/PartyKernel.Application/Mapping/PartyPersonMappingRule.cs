using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.PartyPerson;

/// <summary>
/// Explicit mapping rule for PartyPerson entity DTOs.
/// </summary>
public sealed class PartyPersonMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, PartyPersonResponse>(),
        ObjectMappingPair.Create<Entity, PartyPersonListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public PartyPersonMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(PartyPersonListResponse))
        {
            return new PartyPersonListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.FirstName,
                entity.LastName,
                entity.DateOfBirth,
                entity.IsMinor,
                entity.CreatedAt,
                entity.FullName,
                entity.GivenName,
                entity.MiddleNames,
                entity.FamilyName,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(PartyPersonResponse))
        {
            return new PartyPersonResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.FirstName,
                entity.LastName,
                entity.DateOfBirth,
                entity.IsMinor,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.FullName,
                entity.GivenName,
                entity.MiddleNames,
                entity.FamilyName,
                _ids.Encrypt(entity.PartyId)
            );
        }

        throw new InvalidOperationException(
            $"No PartyPerson mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
