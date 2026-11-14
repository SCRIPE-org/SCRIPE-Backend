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
            return entity.ToListResponse(_ids);
        }

        if (destinationType == typeof(DepartmentResponse))
        {
            return entity.ToResponse(_ids);
        }

        throw new InvalidOperationException(
            $"No Department mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
