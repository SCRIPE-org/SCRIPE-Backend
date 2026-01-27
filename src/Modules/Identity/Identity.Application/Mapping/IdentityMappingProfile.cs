using AutoMapper;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Identity module.
/// Maps between entities and DTOs.
/// NOTE: ID encryption is handled in services, not in AutoMapper.
/// </summary>
public class IdentityMappingProfile : Profile
{
    public IdentityMappingProfile()
    {
        // Admin mappings
        CreateMap<Admin, AdminResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Roles, opt => opt.MapFrom(s => s.AdminRoles));

        CreateMap<Admin, AdminListResponse>().ForMember(d => d.Id, opt => opt.Ignore());

        CreateMap<CreateAdminRequest, Admin>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PasswordHash, opt => opt.Ignore());

        CreateMap<AdminRole, AdminRoleResponse>()
            .ForMember(d => d.RoleId, opt => opt.Ignore())
            .ForMember(d => d.TenantId, opt => opt.Ignore())
            .ForMember(d => d.RoleName, opt => opt.MapFrom(s => s.Role.Name))
            .ForMember(d => d.RoleCode, opt => opt.MapFrom(s => s.Role.Code))
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            );

        // User mappings
        CreateMap<User, UserResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ImageUrl, opt => opt.MapFrom(s => s.ImagePath));

        CreateMap<User, UserListResponse>().ForMember(d => d.Id, opt => opt.Ignore());

        CreateMap<CreateUserRequest, User>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PasswordHash, opt => opt.Ignore());

        // Role mappings
        CreateMap<Role, RoleResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.TenantId, opt => opt.Ignore())
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.Permissions, opt => opt.MapFrom(s => s.RolePermissions));

        CreateMap<Role, RoleListResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            )
            .ForMember(d => d.PermissionCount, opt => opt.MapFrom(s => s.RolePermissions.Count));

        CreateMap<CreateRoleRequest, Role>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.TenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()));

        CreateMap<RolePermission, RolePermissionResponse>()
            .ForMember(d => d.PermissionId, opt => opt.Ignore())
            .ForMember(
                d => d.PermissionCode,
                opt => opt.MapFrom(s => $"{s.Permission.Resource}.{s.Permission.Action}")
            )
            .ForMember(d => d.Description, opt => opt.MapFrom(s => s.Permission.Description))
            .ForMember(
                d => d.Scope,
                opt => opt.MapFrom(s => s.ScopeOverride ?? s.Permission.DefaultScope)
            )
            .ForMember(d => d.RestrictedFields, opt => opt.Ignore());

        // Permission mappings
        CreateMap<Permission, PermissionResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => $"{s.Resource}.{s.Action}"));

        CreateMap<Permission, PermissionListResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PermissionCode, opt => opt.MapFrom(s => $"{s.Resource}.{s.Action}"));

        CreateMap<CreatePermissionRequest, Permission>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Resource, opt => opt.MapFrom(s => s.Resource.ToLowerInvariant()))
            .ForMember(d => d.Action, opt => opt.MapFrom(s => s.Action.ToLowerInvariant()));

        // Tenant mappings
        CreateMap<Tenant, TenantResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentTenantId, opt => opt.Ignore())
            .ForMember(
                d => d.ParentTenantName,
                opt => opt.MapFrom(s => s.ParentTenant != null ? s.ParentTenant.Name : null)
            )
            .ForMember(d => d.ChildCount, opt => opt.MapFrom(s => s.ChildTenants.Count))
            .ForMember(d => d.AdminCount, opt => opt.MapFrom(s => s.AdminRoles.Count));

        CreateMap<Tenant, TenantListResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(
                d => d.ParentTenantName,
                opt => opt.MapFrom(s => s.ParentTenant != null ? s.ParentTenant.Name : null)
            );

        CreateMap<Tenant, TenantTreeNode>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Children, opt => opt.MapFrom(s => s.ChildTenants));

        CreateMap<CreateTenantRequest, Tenant>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentTenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()))
            .ForMember(d => d.HierarchyLevel, opt => opt.Ignore())
            .ForMember(d => d.HierarchyPath, opt => opt.Ignore());
    }
}
