using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Mapping;

using Entity = OrganizationCore.Domain.Entities.Department;

/// <summary>
/// Explicit mapping rule for Department entity DTOs.
/// </summary>
public sealed class DepartmentMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, DepartmentResponse>(),
        ObjectMappingPair.Create<Entity, DepartmentListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public DepartmentMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(DepartmentListResponse))
        {
            return new DepartmentListResponse(_ids.Encrypt(entity.Id), entity.Name);
        }

        if (destinationType == typeof(DepartmentResponse))
        {
            return new DepartmentResponse(
                _ids.Encrypt(entity.Id),
                entity.Name,
                _ids.Encrypt(entity.BranchId),
                entity.ParentDepartmentId.HasValue
                    ? _ids.Encrypt(entity.ParentDepartmentId.Value)
                    : null,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Department mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
