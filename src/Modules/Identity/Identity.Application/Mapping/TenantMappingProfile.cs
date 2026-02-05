using AutoMapper;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Tenant entity mappings.
/// 
/// MAPPING STRATEGY:
/// - Entity → Response DTO: Used by Query Handlers (AutoMapper)
/// - Request DTO → Entity: NOT used (Command Handlers use manual mapping for business logic)
/// 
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
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(d => d.ParentId, opt => opt.MapFrom<TenantParentIdResolver>());
    }
}
