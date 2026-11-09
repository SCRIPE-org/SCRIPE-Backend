using AstraFlow.Mapper;
using Integrations.Application.DTOs;

namespace Integrations.Application.Mapping;

using Entity = Integrations.Domain.Entities.Integration;

/// <summary>
/// Explicit mapping rule for Integration entity DTOs.
/// </summary>
public sealed class IntegrationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, IntegrationResponse>(),
        ObjectMappingPair.Create<Entity, IntegrationListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public IntegrationMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(IntegrationResponse))
        {
            return new IntegrationResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(IntegrationListResponse))
        {
            return new IntegrationListResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.Description,
                entity.IsActive,
                entity.CreatedAt
            );
        }

        throw new InvalidOperationException(
            $"No Integration mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
