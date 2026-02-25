using AutoMapper;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Mapping;

using Entity = Entitlements.Domain.Entities.Feature;

/// <summary>
/// AutoMapper profile for Feature entity mappings.
///
/// MAPPING STRATEGY:
/// - Entity → Response DTO: Used by Query Handlers (AutoMapper)
/// - Request DTO → Entity: NOT used (Command Handlers use manual mapping for business logic)
///
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class FeatureMappingProfile : Profile
{
    public FeatureMappingProfile()
    {
        // Entity -> FeatureResponse
        CreateMap<Entity, FeatureResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new FeatureResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.DisplayNameEn,
                        src.DisplayNameAr,
                        src.Category,
                        src.SortOrder,
                        src.IsVisibleInUI,
                        src.ValueType.ToString(),
                        src.DefaultValue,
                        src.Module,
                        src.Description,
                        src.IsSystem,
                        src.CreatedAt,
                        src.ModifiedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<FeatureIdResolver>());

        // Entity -> FeatureListResponse
        CreateMap<Entity, FeatureListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new FeatureListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.DisplayNameEn,
                        src.DisplayNameAr,
                        src.Category,
                        src.SortOrder,
                        src.IsVisibleInUI,
                        src.ValueType.ToString(),
                        src.DefaultValue,
                        src.Module,
                        src.IsSystem,
                        src.CreatedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<FeatureIdResolver>());
    }
}
