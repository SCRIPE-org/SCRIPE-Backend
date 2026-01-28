using AutoMapper;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Role entity mappings.
/// Single Responsibility: Only handles Role and RolePermission mappings.
/// </summary>
public class RoleMappingProfile : Profile
{
    public RoleMappingProfile()
    {
        // Role -> RoleResponse
        CreateMap<Role, RoleResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<RoleTenantIdResolver>())
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.Permissions, opt => opt.MapFrom(s => s.RolePermissions));

        // Role -> RoleListResponse
        CreateMap<Role, RoleListResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<RoleIdResolver>())
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.PermissionCount, opt => opt.MapFrom(s => s.RolePermissions.Count));

        // RolePermission -> RolePermissionResponse
        CreateMap<RolePermission, RolePermissionResponse>()
            .ForMember(d => d.PermissionId, opt => opt.MapFrom<RolePermissionIdResolver>())
            .ForMember(
                d => d.PermissionCode,
                opt => opt.MapFrom(s => $"{s.Permission.Resource}.{s.Permission.Action}")
            )
            .ForMember(d => d.Description, opt => opt.MapFrom(s => s.Permission.Description))
            .ForMember(
                d => d.Scope,
                opt => opt.MapFrom(s => s.ScopeOverride ?? s.Permission.DefaultScope)
            )
            .ForMember(
                d => d.RestrictedFields,
                opt =>
                    opt.MapFrom(s =>
                        s.RestrictedFieldsJson != null
                            ? s.RestrictedFieldsJson.Split(
                                ',',
                                StringSplitOptions.RemoveEmptyEntries
                            )
                            : Array.Empty<string>()
                    )
            );

        // CreateRoleRequest -> Role
        CreateMap<CreateRoleRequest, Role>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.TenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()));
    }
}
