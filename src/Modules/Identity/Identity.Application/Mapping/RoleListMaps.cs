using AstraFlow.Mapper;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Role"/> list projections using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class RoleListMaps
{
    /// <summary>
    /// Maps a <see cref="RoleListMapModel"/> to a <see cref="RoleListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial RoleListMapDto ToDto(this RoleListMapModel model);

    /// <summary>
    /// Maps a <see cref="RoleListItemMapModel"/> to a <see cref="RoleListItemMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial RoleListItemMapDto ToItemDto(this RoleListItemMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for string lists.
    /// </summary>
    public static IReadOnlyList<string> IdentityStrings(IReadOnlyList<string> value) => value;

    /// <summary>
    /// Converts a domain <see cref="Role"/> entity into a flat <see cref="RoleListMapModel"/>.
    /// </summary>
    public static RoleListMapModel ToListModel(this Role entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new RoleListMapModel
        {
            Id = entity.Id.ToString(),
            NameEn = entity.NameEn,
            Code = entity.Code,
            TenantName = entity.Tenant?.Name,
            IsSystem = entity.IsSystem,
            PermissionCount = entity.RolePermissions.Count,
        };
    }

    /// <summary>
    /// Converts a domain <see cref="Role"/> entity into a flat <see cref="RoleListItemMapModel"/>.
    /// </summary>
    public static RoleListItemMapModel ToListItemModel(this Role entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new RoleListItemMapModel
        {
            Id = ids.Encrypt(entity.Id),
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            Code = entity.Code,
            DescriptionEn = entity.DescriptionEn ?? string.Empty,
            DescriptionAr = entity.DescriptionAr ?? string.Empty,
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = entity.Tenant?.Name,
            IsSystem = entity.IsSystem,
            Priority = entity.Priority,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            GroupNamesEn = entity
                .UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameEn)
                .ToList(),
            GroupNamesAr = entity
                .UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameAr)
                .ToList(),
            DefaultLandingTarget = entity.DefaultLandingTarget,
            IsLandingEnforced = entity.IsLandingEnforced,
            IsTenantSuperAdmin = entity.IsTenantSuperAdmin,
            IsPermissionLocked = entity.IsPermissionLocked,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Role"/> entity to <see cref="RoleListResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static RoleListResponse ToListResponse(this Role entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var model = entity.ToListModel();
        model.Id = ids.Encrypt(entity.Id);
        var dto = model.ToDto();
        return new RoleListResponse(
            dto.Id,
            dto.NameEn,
            dto.Code,
            dto.TenantName,
            dto.IsSystem,
            dto.PermissionCount
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Role"/> entity to <see cref="RoleListItemResponse"/> via <see cref="ToItemDto"/>.
    /// </summary>
    public static RoleListItemResponse ToListItemResponse(this Role entity, SecureIdMapper ids)
    {
        var dto = entity.ToListItemModel(ids).ToItemDto();
        return new RoleListItemResponse(
            dto.Id,
            dto.NameEn,
            dto.NameAr,
            dto.Code,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.TenantId,
            dto.TenantName,
            dto.IsSystem,
            dto.Priority,
            dto.IsActive,
            dto.CreatedAt,
            dto.GroupNamesEn,
            dto.GroupNamesAr,
            dto.DefaultLandingTarget,
            dto.IsLandingEnforced,
            dto.IsTenantSuperAdmin,
            dto.IsPermissionLocked
        );
    }
}
