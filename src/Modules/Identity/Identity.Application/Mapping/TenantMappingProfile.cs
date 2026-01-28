using AutoMapper;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Tenant entity mappings.
/// Single Responsibility: Only handles Tenant mappings.
/// </summary>
public class TenantMappingProfile : Profile
{
    public TenantMappingProfile()
    {
        // Tenant -> TenantResponse
        CreateMap<Tenant, TenantResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(d => d.ParentTenantId, opt => opt.MapFrom<TenantParentIdResolver>())
            .ForMember(
                d => d.ParentTenantName,
                opt => opt.MapFrom(s => s.ParentTenant != null ? s.ParentTenant.Name : null)
            )
            .ForMember(
                d => d.ChildCount,
                opt => opt.MapFrom(s => s.ChildTenants != null ? s.ChildTenants.Count : 0)
            )
            .ForMember(
                d => d.AdminCount,
                opt => opt.MapFrom(s => s.AdminRoles != null ? s.AdminRoles.Count : 0)
            );

        // Tenant -> TenantListResponse
        CreateMap<Tenant, TenantListResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(
                d => d.ParentTenantName,
                opt => opt.MapFrom(s => s.ParentTenant != null ? s.ParentTenant.Name : null)
            );

        // Tenant -> TenantTreeNode
        CreateMap<Tenant, TenantTreeNode>()
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(d => d.Children, opt => opt.MapFrom(s => s.ChildTenants));

        // CreateTenantRequest -> Tenant
        CreateMap<CreateTenantRequest, Tenant>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentTenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()))
            .ForMember(d => d.HierarchyLevel, opt => opt.Ignore())
            .ForMember(d => d.HierarchyPath, opt => opt.Ignore());
    }
}
