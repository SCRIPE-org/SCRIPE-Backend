using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.PartyOrganization;

/// <summary>
/// Explicit mapping rule for PartyOrganization entity DTOs.
/// </summary>
public sealed class PartyOrganizationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, PartyOrganizationResponse>(),
        ObjectMappingPair.Create<Entity, PartyOrganizationListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public PartyOrganizationMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(PartyOrganizationListResponse))
        {
            return new PartyOrganizationListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.LegalName,
                entity.TaxId,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(PartyOrganizationResponse))
        {
            return new PartyOrganizationResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PartyId),
                entity.LegalName,
                entity.TaxId,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No PartyOrganization mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
