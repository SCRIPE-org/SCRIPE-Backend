using AstraFlow.Mapper;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated hierarchy mapper for <see cref="TenantTreeNode"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class TenantTreeMaps
{
    /// <summary>
    /// Maps a <see cref="TenantTreeNodeMapModel"/> to a <see cref="TenantTreeNodeMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial TenantTreeNodeMapDto ToDto(this TenantTreeNodeMapModel model);

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for child tenant tree nodes.
    /// </summary>
    public static IReadOnlyList<TenantTreeNode> IdentityChildren(
        IReadOnlyList<TenantTreeNode> value
    ) => value;

    /// <summary>
    /// Converts a domain <see cref="Tenant"/> entity into a flat <see cref="TenantTreeNodeMapModel"/>.
    /// </summary>
    public static TenantTreeNodeMapModel ToModel(
        this Tenant entity,
        SecureIdMapper ids,
        IMapper mapper
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(mapper);

        return new TenantTreeNodeMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            Code = entity.Code,
            Level = entity.HierarchyLevel,
            IsActive = entity.IsActive,
            Description = entity.Description,
            ParentId = ids.Encrypt(entity.ParentTenantId),
            EditionName = entity.EditionName,
            EditionEndDate = entity.EditionEndDate,
            IsSuspended = entity.IsSuspended,
            SuspensionType = entity.SuspensionType,
            SuspensionReason = entity.SuspensionReason,
            TenantKind = entity.Kind.ToString(),
            Children = mapper.Map<List<TenantTreeNode>>(
                entity.ChildTenants != null ? entity.ChildTenants.ToList() : new List<Tenant>()
            ),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Tenant"/> entity to <see cref="TenantTreeNode"/> via <see cref="ToDto"/>.
    /// </summary>
    public static TenantTreeNode ToTreeNode(this Tenant entity, SecureIdMapper ids, IMapper mapper)
    {
        var dto = entity.ToModel(ids, mapper).ToDto();
        return new TenantTreeNode
        {
            Id = dto.Id,
            Name = dto.Name,
            Code = dto.Code,
            Level = dto.Level,
            IsActive = dto.IsActive,
            Description = dto.Description,
            ParentId = dto.ParentId,
            EditionName = dto.EditionName,
            EditionEndDate = dto.EditionEndDate,
            IsSuspended = dto.IsSuspended,
            SuspensionType = dto.SuspensionType,
            SuspensionReason = dto.SuspensionReason,
            TenantKind = dto.TenantKind,
            Children = dto.Children,
        };
    }
}
