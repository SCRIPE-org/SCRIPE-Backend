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
        ObjectMappingPair.Create<Entity, DepartmentListResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public DepartmentMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(DepartmentListResponse))
        {
            var displayName = !string.IsNullOrWhiteSpace(entity.Name)
                ? entity.Name
                : entity.NameEn;
            var nameEn = !string.IsNullOrWhiteSpace(entity.NameEn)
                ? entity.NameEn
                : displayName;
            var nameAr = !string.IsNullOrWhiteSpace(entity.NameAr)
                ? entity.NameAr
                : nameEn;

            return new DepartmentListResponse(
                _ids.Encrypt(entity.Id),
                displayName,
                entity.Code,
                nameEn,
                nameAr,
                _ids.Encrypt(entity.BranchId),
                entity.BranchNavigation?.Name,
                entity.ParentDepartmentId.HasValue ? _ids.Encrypt(entity.ParentDepartmentId.Value) : null,
                entity.ParentDepartmentNavigation?.Name,
                entity.IsActive,
                entity.Description,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        if (destinationType == typeof(DepartmentResponse))
        {
            var displayName = !string.IsNullOrWhiteSpace(entity.Name)
                ? entity.Name
                : entity.NameEn;
            var nameEn = !string.IsNullOrWhiteSpace(entity.NameEn)
                ? entity.NameEn
                : displayName;
            var nameAr = !string.IsNullOrWhiteSpace(entity.NameAr)
                ? entity.NameAr
                : nameEn;

            return new DepartmentResponse(
                _ids.Encrypt(entity.Id),
                displayName,
                _ids.Encrypt(entity.BranchId),
                entity.ParentDepartmentId.HasValue ? _ids.Encrypt(entity.ParentDepartmentId.Value) : null,
                entity.CreatedAt,
                entity.ModifiedAt,
                entity.Code,
                nameEn,
                nameAr,
                entity.BranchNavigation?.Name,
                entity.ParentDepartmentNavigation?.Name,
                entity.IsActive,
                entity.Description);
        }

        throw new InvalidOperationException(
            $"No Department mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'.");
    }
}
