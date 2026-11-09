using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.ContactPoint;

/// <summary>
/// Explicit mapping rule for ContactPoint entity DTOs.
/// </summary>
public sealed class ContactPointMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, ContactPointResponse>(),
        ObjectMappingPair.Create<Entity, ContactPointListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public ContactPointMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(ContactPointListResponse))
        {
            return new ContactPointListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.Type.ToString(),
                entity.Value,
                entity.IsPrimary,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(ContactPointResponse))
        {
            return new ContactPointResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.Type.ToString(),
                entity.Value,
                entity.IsPrimary,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No ContactPoint mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
