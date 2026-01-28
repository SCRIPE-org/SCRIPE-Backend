using AutoMapper;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Admin entity mappings.
/// Single Responsibility: Only handles Admin and AdminRole mappings.
/// </summary>
public class AdminMappingProfile : Profile
{
    public AdminMappingProfile()
    {
        // Admin -> AdminResponse (with roles)
        CreateMap<Admin, AdminResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<AdminIdResolver>())
            .ForMember(
                d => d.Roles,
                opt => opt.MapFrom(s => s.AdminRoles.Where(ar => !ar.IsDeleted))
            );

        // Admin -> AdminListResponse
        CreateMap<Admin, AdminListResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<AdminIdResolver>());

        // AdminRole -> AdminRoleResponse
        CreateMap<AdminRole, AdminRoleResponse>()
            .ForMember(d => d.RoleId, opt => opt.MapFrom<AdminRoleIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<AdminRoleTenantIdResolver>())
            .ForMember(d => d.RoleName, opt => opt.MapFrom(s => s.Role.Name))
            .ForMember(d => d.RoleCode, opt => opt.MapFrom(s => s.Role.Code))
            .ForMember(
                d => d.TenantName,
                opt => opt.MapFrom(s => s.Tenant != null ? s.Tenant.Name : null)
            );

        // CreateAdminRequest -> Admin
        CreateMap<CreateAdminRequest, Admin>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PasswordHash, opt => opt.Ignore());
    }
}
