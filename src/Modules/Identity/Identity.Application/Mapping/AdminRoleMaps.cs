using AstraFlow.Mapper;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat AdminRole projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class AdminRoleMapModel
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleNameEn { get; set; } = string.Empty;
    public string RoleNameAr { get; set; } = string.Empty;
    public string RoleCode { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string? TenantName { get; set; }
    public bool InheritToChildren { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="AdminRole"/> records.
/// </summary>
public sealed class AdminRoleMapDto
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleNameEn { get; set; } = string.Empty;
    public string RoleNameAr { get; set; } = string.Empty;
    public string RoleCode { get; set; } = string.Empty;
    public string? TenantId { get; set; }
    public string? TenantName { get; set; }
    public bool InheritToChildren { get; set; }

    [AstraValueConverter(typeof(AdminRoleMaps), nameof(AdminRoleMaps.IdentityNullableDateTime))]
    public DateTime? ExpiresAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="AdminRole"/> using AstraFlow 2.3.0 Roslyn generator.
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
            dto.ExpiresAt
        );
    }
}
