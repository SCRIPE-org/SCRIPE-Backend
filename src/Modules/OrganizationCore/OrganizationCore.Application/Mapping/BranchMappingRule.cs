using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.Branch;

/// <summary>
/// Explicit mapping rule for Branch entity DTOs.
/// </summary>
public sealed class BranchMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, BranchResponse>(),
        ObjectMappingPair.Create<Entity, BranchListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public BranchMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(BranchListResponse))
        {
            return new BranchListResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                entity.TimeZone
            );
        }

        if (destinationType == typeof(BranchResponse))
        {
            return new BranchResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                _ids.Encrypt(entity.BusinessUnitId),
                entity.TimeZone,
                entity.CreatedAt,
                entity.ModifiedAt);
        }

        throw new InvalidOperationException(
            $"No Branch mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}
