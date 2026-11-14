using AstraFlow.Mapper;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat Admin list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Sensitive credential-lifecycle flags are excluded from generated mappings per AFM001 sensitive-member rules.
/// </summary>
public sealed class AdminListMapModel
{
    public string Id { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? ProfileImageUrl { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? TenantId { get; set; }
    public string? TenantName { get; set; }
    public bool IsSuperAdmin { get; set; }
    public IReadOnlyList<string> RoleNamesEn { get; set; } = [];
    public IReadOnlyList<string> RoleNamesAr { get; set; } = [];
    public IReadOnlyList<string> GroupNamesEn { get; set; } = [];
    public IReadOnlyList<string> GroupNamesAr { get; set; } = [];
    public string? Notes { get; set; }
    public bool CanModify { get; set; } = true;
    public bool IsAccountActivated { get; set; } = true;
    public bool IsProtected { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Admin"/> list items.
/// </summary>
public sealed class AdminListMapDto
{
    public string Id { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? ProfileImageUrl { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityNullableDateTime))]
    public DateTime? LastLoginAt { get; set; }

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    public string? TenantId { get; set; }
    public string? TenantName { get; set; }
    public bool IsSuperAdmin { get; set; }

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityStrings))]
    public IReadOnlyList<string> RoleNamesEn { get; set; } = [];

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityStrings))]
    public IReadOnlyList<string> RoleNamesAr { get; set; } = [];

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityStrings))]
    public IReadOnlyList<string> GroupNamesEn { get; set; } = [];

    [AstraValueConverter(typeof(AdminListMaps), nameof(AdminListMaps.IdentityStrings))]
    public IReadOnlyList<string> GroupNamesAr { get; set; } = [];

    public string? Notes { get; set; }
    public bool CanModify { get; set; } = true;
    public bool IsAccountActivated { get; set; } = true;
    public bool IsProtected { get; set; }
}

/// <summary>
/// Compile-time source-generated list mapper for <see cref="Admin"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class AdminListMaps
{
    /// <summary>
    /// Maps an <see cref="AdminListMapModel"/> to an <see cref="AdminListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AdminListMapDto ToDto(this AdminListMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for string lists.
    /// </summary>
    public static IReadOnlyList<string> IdentityStrings(IReadOnlyList<string> value) => value;

    /// <summary>
    /// Converts a domain <see cref="Admin"/> entity into a flat <see cref="AdminListMapModel"/>.
    /// </summary>
    public static AdminListMapModel ToModel(this Admin entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new AdminListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Username = entity.Username,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            PhoneNumber = entity.PhoneNumber,
            Email = entity.Email,
            ProfileImageUrl = entity.ProfileImageUrl,
            IsActive = entity.IsActive,
            LastLoginAt = entity.LastLoginAt,
            CreatedAt = entity.CreatedAt,
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = entity.Tenant?.Name,
            IsSuperAdmin = entity.IsSuperAdmin,
            RoleNamesEn = entity
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameEn)
                .ToList(),
            RoleNamesAr = entity
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameAr)
                .ToList(),
            GroupNamesEn = entity
                .AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                .Select(aug => aug.UserGroup!.NameEn)
                .ToList(),
            GroupNamesAr = entity
                .AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                .Select(aug => aug.UserGroup!.NameAr)
                .ToList(),
            Notes = entity.Notes,
            CanModify = true,
            IsAccountActivated = entity.IsAccountActivated,
            IsProtected = entity.IsProtected,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Admin"/> entity to <see cref="AdminListResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static AdminListResponse ToListResponse(this Admin entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new AdminListResponse(
            dto.Id,
            dto.Username,
            dto.FirstName,
            dto.LastName,
            dto.PhoneNumber,
            dto.Email,
            dto.ProfileImageUrl,
            dto.IsActive,
            dto.LastLoginAt,
            dto.CreatedAt,
            dto.TenantId,
            dto.TenantName,
            dto.IsSuperAdmin,
            dto.RoleNamesEn,
            dto.RoleNamesAr,
            dto.GroupNamesEn,
            dto.GroupNamesAr,
            dto.Notes,
            CanModify: dto.CanModify,
            IsAccountActivated: dto.IsAccountActivated,
            MustChangePassword: entity.MustChangePassword,
            IsProtected: dto.IsProtected
        );
    }
}
