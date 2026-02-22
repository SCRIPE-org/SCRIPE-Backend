using AutoMapper;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Role entity mappings.
///
/// MAPPING STRATEGY:
/// - Entity → Response DTO: Used by Query Handlers (AutoMapper)
/// - Request DTO → Entity: NOT used (Command Handlers use manual mapping for business logic)
///
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class RoleMappingProfile : Profile
{
    public RoleMappingProfile()
    {
        // RolePermission -> RolePermissionResponse (must be defined first)
        CreateMap<RolePermission, RolePermissionResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new RolePermissionResponse(
                        ctx.Mapper.Map<string>(src.PermissionId),
                        $"{src.Permission.Resource}.{src.Permission.Action}",
                        src.Permission.DescriptionEn,
                        src.Permission.DescriptionAr,
                        src.ScopeOverride ?? src.Permission.DefaultScope,
                        src.RestrictedFieldsJson != null
                            ? System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                                src.RestrictedFieldsJson
                            )
                            ?? new List<string>()
                            : new List<string>()
                    )
            )
            .ForMember(d => d.PermissionId, opt => opt.MapFrom<RolePermissionIdResolver>());

        // Role -> RoleResponse
        CreateMap<Role, RoleResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new RoleResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.NameEn,
                        src.NameAr,
                        src.Code,
                        src.DescriptionEn,
                        src.DescriptionAr,
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.IsSystem,
                        src.Priority,
                        src.IsActive,
                        src.CreatedAt,
                        ctx.Mapper.Map<IReadOnlyList<RolePermissionResponse>>(src.RolePermissions),
                        src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameEn)
                            .ToList(),
                        src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameAr)
                            .ToList()
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<RoleTenantIdResolver>());

        // Role -> RoleListResponse
        CreateMap<Role, RoleListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new RoleListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.NameEn,
                        src.Code,
                        src.Tenant?.Name,
                        src.IsSystem,
                        src.RolePermissions.Count
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>());

        // Role -> RoleListItemResponse (no embedded permissions)
        CreateMap<Role, RoleListItemResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new RoleListItemResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.NameEn,
                        src.NameAr,
                        src.Code,
                        src.DescriptionEn,
                        src.DescriptionAr,
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.IsSystem,
                        src.Priority,
                        src.IsActive,
                        src.CreatedAt,
                        // Get group names from UserGroupRoles navigation property
                        src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameEn)
                            .ToList(),
                        src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                            .Select(ugr => ugr.UserGroup!.NameAr)
                            .ToList()
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<RoleTenantIdResolver>());
    }
}
