using AutoMapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AutoMapper profile for FeatureOverride entity mappings.
/// </summary>
public class OverrideMappingProfile : Profile
{
    public OverrideMappingProfile()
    {
        // TenantFeatureOverride -> FeatureOverrideResponse
        CreateMap<TenantFeatureOverride, FeatureOverrideResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new FeatureOverrideResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        ctx.Mapper.Map<string>(src.TenantId),
                        ctx.Mapper.Map<string>(src.FeatureId),
                        src.Feature != null ? src.Feature.Name : "Unknown",
                        src.Value,
                        src.Feature != null ? src.Feature.ValueType.ToString() : "String",
                        src.Reason,
                        src.CreatedAt,
                        src.ModifiedAt,
                        src.CostAdjustment?.AmountUsd,
                        src.CostAdjustment?.Reason
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<OverrideIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<OverrideTenantIdResolver>())
            .ForMember(d => d.FeatureId, opt => opt.MapFrom<OverrideFeatureIdResolver>());
    }
}
