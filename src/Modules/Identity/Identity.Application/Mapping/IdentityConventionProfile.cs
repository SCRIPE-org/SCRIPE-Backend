using AstraFlow.Mapper.Conventions;
using Core.Application.Mapping.Resolvers;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AstraFlow v1.6.0 convention mapping profile for the Identity module.
///
/// <para>
/// This profile handles ALL Identity entity → DTO mappings using the fluent
/// convention API (ForMember, MapFrom, ConvertUsing, ReverseMap). Complex mappings
/// that require nested child mapping or recursive tree structures remain in
/// <see cref="IdentityMappingRule"/> as explicit rules.
/// </para>
///
/// <para>
/// IDs are encrypted via <see cref="IIdEncryptionService"/> passed at construction
/// time. The profile is instantiated by <c>AddCoreApplication</c> via a late-binding
/// service resolution pattern that avoids any mid-registration DI anti-patterns.
/// </para>
///
/// <para>
/// Pairs registered here (simple, non-recursive):
/// <list type="bullet">
///   <item>User → UserListResponse</item>
///   <item>User → UserResponse</item>
///   <item>Permission → PermissionResponse</item>
///   <item>Permission → PermissionListResponse</item>
///   <item>Role → RoleListResponse</item>
///   <item>Role → RoleListItemResponse</item>
/// </list>
/// </para>
///
/// <para>
/// Pairs kept in explicit rule (complex / recursive):
/// <list type="bullet">
///   <item>Admin → AdminResponse (nested AdminRoles + permission aggregation)</item>
///   <item>Admin → AdminListResponse (multi-list computed fields)</item>
///   <item>AdminRole → AdminRoleResponse</item>
///   <item>Role → RoleResponse (nested RolePermissions)</item>
///   <item>RolePermission → RolePermissionResponse</item>
///   <item>Tenant → TenantResponse</item>
///   <item>Tenant → TenantListResponse</item>
///   <item>Tenant → TenantTreeNode (recursive)</item>
/// </list>
/// </para>
/// </summary>
public sealed class IdentityConventionProfile : ConventionMappingProfile
{
    public IdentityConventionProfile()
    {
        // ── User → UserListResponse ──────────────────────────────────────────────
        CreateMap<User, UserListResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.Username, m => m.Required())
            .ForMember(d => d.FirstName, m => m.Required())
            .ForMember(d => d.LastName, m => m.Required())
            .ForMember(d => d.Email, m => m.Required())
            .ForMember(d => d.IsActive, m => m.Required());

        // ── User → UserResponse (full detail) ───────────────────────────────────
        CreateMap<User, UserResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.Username, m => m.Required())
            .ForMember(d => d.FirstName, m => m.Required())
            .ForMember(d => d.LastName, m => m.Required())
            .ForMember(d => d.MiddleName, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Email, m => m.Required())
            .ForMember(d => d.IsEmailVerified, m => m.Required())
            .ForMember(d => d.PhoneNumber, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.IsPhoneVerified, m => m.Required())
            .ForMember(d => d.BirthDate, m => m.MapFrom(s => s.BirthDate))
            .ForMember(d => d.Gender, m => m.MapFrom(s => s.Gender))
            .ForMember(d => d.ImageUrl, m => m.MapFrom(s => s.ImagePath ?? string.Empty))
            .ForMember(d => d.Country, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Government, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.City, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.IsActive, m => m.Required())
            .ForMember(d => d.LastLoginAt, m => m.MapFrom(s => s.LastLoginAt))
            .ForMember(d => d.CreatedAt, m => m.Required());

        // ── Permission → PermissionResponse ────────────────────────────────────
        CreateMap<Permission, PermissionResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.Resource, m => m.Required())
            .ForMember(d => d.Action, m => m.Required())
            .ForMember(d => d.Code, m => m.MapFrom(s => $"{s.Resource}.{s.Action}"))
            .ForMember(d => d.DefaultScope, m => m.MapFrom(s => s.DefaultScope))
            .ForMember(d => d.DescriptionEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DescriptionAr, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.NameEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.NameAr, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Category, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DisplayOrder, m => m.Required());

        // ── Permission → PermissionListResponse ─────────────────────────────────
        // Note: field is PermissionCode (not Code) in PermissionListResponse
        CreateMap<Permission, PermissionListResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.PermissionCode, m => m.MapFrom(s => $"{s.Resource}.{s.Action}"))
            .ForMember(d => d.DescriptionEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DescriptionAr, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.Category, m => m.NullSubstitute(string.Empty));

        // ── Role → RoleListResponse ─────────────────────────────────────────────
        CreateMap<Role, RoleListResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.NameEn, m => m.Required())
            .ForMember(d => d.Code, m => m.Required())
            .ForMember(
                d => d.TenantName,
                m => m.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.PermissionCount, m => m.MapFrom(s => s.RolePermissions.Count));

        // ── Role → RoleListItemResponse ─────────────────────────────────────────
        // Note: GroupNamesEn/Ar (not UserGroupNamesEn/Ar) in RoleListItemResponse
        CreateMap<Role, RoleListItemResponse>()
            .ForMember(d => d.Id, m => m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt))
            .ForMember(d => d.NameEn, m => m.Required())
            .ForMember(d => d.NameAr, m => m.Required())
            .ForMember(d => d.Code, m => m.Required())
            .ForMember(d => d.DescriptionEn, m => m.NullSubstitute(string.Empty))
            .ForMember(d => d.DescriptionAr, m => m.NullSubstitute(string.Empty))
            .ForMember(
                d => d.TenantId,
                m => m.ConvertUsing(s => s.TenantId, SecureIdEncryptResolver.EncryptNullable)
            )
            .ForMember(
                d => d.TenantName,
                m => m.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.IsSystem, m => m.Required())
            .ForMember(d => d.Priority, m => m.Required())
            .ForMember(d => d.IsActive, m => m.Required())
            .ForMember(d => d.CreatedAt, m => m.Required())
            .ForMember(
                d => d.GroupNamesEn,
                m =>
                    m.MapFrom(s =>
                        s.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameEn)
                            .ToList()
                    )
            )
            .ForMember(
                d => d.GroupNamesAr,
                m =>
                    m.MapFrom(s =>
                        s.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameAr)
                            .ToList()
                    )
            );
    }
}
