using AutoMapper;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Tenant entity mappings.
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class TenantMappingProfile : Profile
{
    public TenantMappingProfile()
    {
        // Tenant -> TenantResponse
        CreateMap<Tenant, TenantResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new TenantResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.Code,
                        src.ParentTenantId.HasValue
                            ? ctx.Mapper.Map<string>(src.ParentTenantId)
                            : null,
                        src.ParentTenant?.Name,
                        src.HierarchyLevel,
                        src.Description,
                        src.Address,
                        src.IsActive,
                        src.CreatedAt,
                        src.ChildTenants?.Count ?? 0,
                        src.AdminRoles?.Count ?? 0
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(d => d.ParentTenantId, opt => opt.MapFrom<TenantParentIdResolver>());

        // Tenant -> TenantListResponse
        CreateMap<Tenant, TenantListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new TenantListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.Code,
                        src.ParentTenant?.Name,
                        src.HierarchyLevel,
                        src.IsActive
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>());

        // Tenant -> TenantTreeNode
        CreateMap<Tenant, TenantTreeNode>()
            .ConstructUsing(
                (src, ctx) =>
                    new TenantTreeNode(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.Code,
                        src.HierarchyLevel,
                        src.IsActive,
                        src.Description,
                        src.ParentTenantId.HasValue
                            ? ctx.Mapper.Map<string>(src.ParentTenantId)
                            : null,
                        ctx.Mapper.Map<IReadOnlyList<TenantTreeNode>>(
                            src.ChildTenants ?? new List<Tenant>()
                        )
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>());

        // CreateTenantRequest -> Tenant
        CreateMap<CreateTenantRequest, Tenant>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.ParentTenantId, opt => opt.Ignore())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => s.Code.ToUpperInvariant()))
            .ForMember(d => d.HierarchyLevel, opt => opt.Ignore())
            .ForMember(d => d.HierarchyPath, opt => opt.Ignore());
    }
}
