using System.Text.Json;
using AstraFlow.Mapper;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Role"/> and <see cref="RolePermission"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class RoleMaps
{
    /// <summary>
    /// Maps a <see cref="RolePermissionMapModel"/> to a <see cref="RolePermissionMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial RolePermissionMapDto ToDto(this RolePermissionMapModel model);

    /// <summary>
    /// Maps a <see cref="RoleMapModel"/> to a <see cref="RoleMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial RoleMapDto ToDto(this RoleMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for role permission lists.
    /// </summary>
    public static IReadOnlyList<RolePermissionResponse> IdentityRolePermissions(
        IReadOnlyList<RolePermissionResponse> value
    ) => value;

    /// <summary>
    /// Identity converter for string lists.
    /// </summary>
    public static IReadOnlyList<string> IdentityStrings(IReadOnlyList<string> value) => value;

    /// <summary>
    /// Identity converter for byte array concurrency tokens.
    /// </summary>
    public static byte[]? IdentityBytes(byte[]? value) => value;

    /// <summary>
    /// Converts a domain <see cref="RolePermission"/> entity into a flat <see cref="RolePermissionMapModel"/>.
    /// </summary>
    public static RolePermissionMapModel ToModel(this RolePermission entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new RolePermissionMapModel
        {
            PermissionId = ids.Encrypt(entity.PermissionId),
            PermissionCode = $"{entity.Permission.Resource}.{entity.Permission.Action}",
            DescriptionEn = entity.Permission.DescriptionEn,
            DescriptionAr = entity.Permission.DescriptionAr,
            Scope = entity.ScopeOverride ?? entity.Permission.DefaultScope,
            RecordScope = entity.RecordScope,
            RestrictedFields =
                entity.RestrictedFieldsJson != null
                    ? JsonSerializer.Deserialize<List<string>>(entity.RestrictedFieldsJson)
                        ?? new List<string>()
                    : new List<string>(),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="RolePermission"/> entity to <see cref="RolePermissionResponse"/> via <see cref="ToDto(RolePermissionMapModel)"/>.
    /// </summary>
    public static RolePermissionResponse ToResponse(this RolePermission entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new RolePermissionResponse(
            dto.PermissionId,
            dto.PermissionCode,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.Scope,
            dto.RestrictedFields,
            dto.RecordScope
        );
    }

    /// <summary>
    /// Converts a domain <see cref="Role"/> entity into a flat <see cref="RoleMapModel"/>.
    /// </summary>
    public static RoleMapModel ToModel(this Role entity, SecureIdMapper ids, IMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(mapper);

        return new RoleMapModel
        {
            Id = ids.Encrypt(entity.Id),
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            Code = entity.Code,
            DescriptionEn = entity.DescriptionEn,
            DescriptionAr = entity.DescriptionAr,
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = entity.Tenant?.Name,
            IsSystem = entity.IsSystem,
            Priority = entity.Priority,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            Permissions = mapper.Map<IReadOnlyList<RolePermissionResponse>>(entity.RolePermissions),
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
            RowVersion = entity.RowVersion,
            IsTenantSuperAdmin = entity.IsTenantSuperAdmin,
            IsPermissionLocked = entity.IsPermissionLocked,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Role"/> entity to <see cref="RoleResponse"/> via <see cref="ToDto(RoleMapModel)"/>.
    /// </summary>
    public static RoleResponse ToResponse(this Role entity, SecureIdMapper ids, IMapper mapper)
    {
        var dto = entity.ToModel(ids, mapper).ToDto();
        return new RoleResponse(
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
            dto.Permissions,
            dto.GroupNamesEn,
            dto.GroupNamesAr,
            dto.DefaultLandingTarget,
            dto.IsLandingEnforced,
            dto.RowVersion,
            dto.IsTenantSuperAdmin,
            dto.IsPermissionLocked
        );
    }
}
