using AstraFlow.Mapper;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="AdminRole"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class AdminRoleMaps
{
    /// <summary>
    /// Maps an <see cref="AdminRoleMapModel"/> to an <see cref="AdminRoleMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AdminRoleMapDto ToDto(this AdminRoleMapModel model);

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="AdminRole"/> entity into a flat <see cref="AdminRoleMapModel"/>.
    /// </summary>
    public static AdminRoleMapModel ToModel(this AdminRole entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new AdminRoleMapModel
        {
            RoleId = ids.Encrypt(entity.RoleId),
            RoleNameEn = entity.Role?.NameEn ?? string.Empty,
            RoleNameAr = entity.Role?.NameAr ?? string.Empty,
            RoleCode = entity.Role?.Code ?? string.Empty,
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = entity.Tenant?.Name,
            InheritToChildren = entity.InheritToChildren,
            ExpiresAt = entity.ExpiresAt,
            IsTenantSuperAdmin = entity.Role?.IsTenantSuperAdmin ?? false,
            Priority = entity.Role?.Priority ?? 0,
            IsPermissionLocked = entity.Role?.IsPermissionLocked ?? false,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="AdminRole"/> entity to <see cref="AdminRoleResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static AdminRoleResponse ToResponse(this AdminRole entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new AdminRoleResponse(
            dto.RoleId,
            dto.RoleNameEn,
            dto.RoleNameAr,
            dto.RoleCode,
            dto.TenantId,
            dto.TenantName,
            dto.InheritToChildren,
            dto.ExpiresAt,
            dto.IsTenantSuperAdmin,
            dto.Priority,
            dto.IsPermissionLocked
        );
    }
}
