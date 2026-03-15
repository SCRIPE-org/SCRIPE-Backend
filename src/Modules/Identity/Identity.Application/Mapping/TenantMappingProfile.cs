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
                        src.IsSuspended,
                        src.SuspensionType,
                        src.SuspensionReason,
                        src.CreatedAt,
                        src.ChildTenants?.Count ?? 0,
                        src.AdminRoles?.Count ?? 0,
                        src.EditionName,
                        src.EditionEndDate,
                        PrimaryDomain: src.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
                        DomainCount: src.Domains?.Count ?? 0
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
                        src.IsActive,
                        PrimaryDomain: src.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
                        DomainCount: src.Domains?.Count ?? 0
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>());

        // Tenant -> TenantTreeNode
        CreateMap<Tenant, TenantTreeNode>()
            .ForMember(d => d.Id, opt => opt.MapFrom<TenantIdResolver>())
            .ForMember(d => d.Name, opt => opt.MapFrom(src => src.Name))
            .ForMember(d => d.Code, opt => opt.MapFrom(src => src.Code))
            .ForMember(d => d.Level, opt => opt.MapFrom(src => src.HierarchyLevel))
            .ForMember(d => d.IsActive, opt => opt.MapFrom(src => src.IsActive))
            .ForMember(d => d.Description, opt => opt.MapFrom(src => src.Description))
            .ForMember(d => d.ParentId, opt => opt.MapFrom<TenantParentIdResolver>())
            .ForMember(d => d.EditionName, opt => opt.MapFrom(src => src.EditionName))
            .ForMember(d => d.EditionEndDate, opt => opt.MapFrom(src => src.EditionEndDate))
            .ForMember(d => d.IsSuspended, opt => opt.MapFrom(src => src.IsSuspended))
            .ForMember(d => d.SuspensionType, opt => opt.MapFrom(src => src.SuspensionType))
            .ForMember(d => d.SuspensionReason, opt => opt.MapFrom(src => src.SuspensionReason))
            .ForMember(
                d => d.Children,
                opt =>
                    opt.MapFrom(src =>
                        src.ChildTenants != null ? src.ChildTenants.ToList() : new List<Tenant>()
                    )
            );
    }
}
