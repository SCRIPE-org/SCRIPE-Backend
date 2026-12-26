using AstraFlow.Mapper;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated list mapper for <see cref="Admin"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class UserListMaps
{
    /// <summary>
    /// Maps an <see cref="UserListMapModel"/> to an <see cref="AdminListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial UserListMapDto ToDto(this UserListMapModel model);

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
    /// Converts a domain <see cref="Admin"/> entity into a flat <see cref="UserListMapModel"/>.
    /// </summary>
    public static UserListMapModel ToModel(
        this global::Identity.Domain.Entities.User entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new UserListMapModel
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
                .UserRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameEn)
                .ToList(),
            RoleNamesAr = entity
                .UserRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameAr)
                .ToList(),
            GroupNamesEn = entity
                .UserGroupMemberships.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                .Select(aug => aug.UserGroup!.NameEn)
                .ToList(),
            GroupNamesAr = entity
                .UserGroupMemberships.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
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
    public static UserListResponse ToListResponse(
        this global::Identity.Domain.Entities.User entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new UserListResponse(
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
