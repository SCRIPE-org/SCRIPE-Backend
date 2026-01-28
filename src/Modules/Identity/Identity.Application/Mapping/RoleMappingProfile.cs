using AutoMapper;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Role entity mappings.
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
                        src.Permission.Description,
                        src.ScopeOverride ?? src.Permission.DefaultScope,
                        src.RestrictedFieldsJson != null
                            ? src
                                .RestrictedFieldsJson.Split(
                                    ',',
                                    StringSplitOptions.RemoveEmptyEntries
                                )
                                .ToList()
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
                        src.Name,
                        src.Code,
                        src.Description,
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.IsSystem,
                        src.Priority,
                        src.IsActive,
                        src.CreatedAt,
                        ctx.Mapper.Map<IReadOnlyList<RolePermissionResponse>>(src.RolePermissions)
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
                        src.Name,
                        src.Code,
                        src.Tenant?.Name,
                        src.IsSystem,
                        src.RolePermissions.Count
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>());

        // CreateRoleRequest -> Role
        CreateMap<CreateRoleRequest, Role>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.TenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()));
    }
}
