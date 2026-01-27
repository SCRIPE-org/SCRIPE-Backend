using AutoMapper;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Site;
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
            .ForMember(d => d.SiteId, opt => opt.Ignore())
            .ForMember(d => d.RoleName, opt => opt.MapFrom(s => s.Role.Name))
            .ForMember(d => d.RoleCode, opt => opt.MapFrom(s => s.Role.Code))
            .ForMember(
                d => d.SiteName,
                opt => opt.MapFrom(s => s.Site != null ? s.Site.Name : null)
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
            .ForMember(d => d.SiteId, opt => opt.Ignore())
            .ForMember(
                d => d.SiteName,
                opt => opt.MapFrom(s => s.Site != null ? s.Site.Name : null)
            )
            .ForMember(d => d.Permissions, opt => opt.MapFrom(s => s.RolePermissions));

        CreateMap<Role, RoleListResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(
                d => d.SiteName,
                opt => opt.MapFrom(s => s.Site != null ? s.Site.Name : null)
            )
            .ForMember(d => d.PermissionCount, opt => opt.MapFrom(s => s.RolePermissions.Count));

        CreateMap<CreateRoleRequest, Role>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.SiteId, opt => opt.Ignore())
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

        // Site mappings
        CreateMap<Site, SiteResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentSiteId, opt => opt.Ignore())
            .ForMember(
                d => d.ParentSiteName,
                opt => opt.MapFrom(s => s.ParentSite != null ? s.ParentSite.Name : null)
            )
            .ForMember(d => d.ChildCount, opt => opt.MapFrom(s => s.ChildSites.Count))
            .ForMember(d => d.AdminCount, opt => opt.MapFrom(s => s.AdminRoles.Count));

        CreateMap<Site, SiteListResponse>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(
                d => d.ParentSiteName,
                opt => opt.MapFrom(s => s.ParentSite != null ? s.ParentSite.Name : null)
            );

        CreateMap<Site, SiteTreeNode>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Children, opt => opt.MapFrom(s => s.ChildSites));

        CreateMap<CreateSiteRequest, Site>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentSiteId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()))
            .ForMember(d => d.HierarchyLevel, opt => opt.Ignore())
            .ForMember(d => d.HierarchyPath, opt => opt.Ignore());
    }
}
