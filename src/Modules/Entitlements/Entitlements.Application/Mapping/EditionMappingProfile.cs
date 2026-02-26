using AutoMapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AutoMapper profile for Edition entity mappings.
/// </summary>
public class EditionMappingProfile : Profile
{
    public EditionMappingProfile()
    {
        // EditionFeature -> EditionFeatureDto
        CreateMap<EditionFeature, EditionFeatureDto>()
            .ConstructUsing(
                (src, ctx) =>
                    new EditionFeatureDto(
                        ctx.Mapper.Map<string>(src.FeatureId),
                        src.Feature.Name,
                        src.Value,
                        src.Feature.ValueType.ToString()
                    )
            )
            .ForMember(d => d.FeatureId, opt => opt.MapFrom<EditionFeatureFeatureIdResolver>());

        // EditionBundle -> EditionBundleDto
        CreateMap<EditionBundle, EditionBundleDto>()
            .ConstructUsing(
                (src, ctx) =>
                    new EditionBundleDto(
                        ctx.Mapper.Map<string>(src.BundleId),
                        src.Bundle.Name,
                        src.Bundle.DisplayNameEn,
                        src.Bundle.DisplayNameAr,
                        src.Bundle.Description,
                        src.Bundle.PermissionRules != null
                            ? src.Bundle.PermissionRules.Count(r => !r.IsDeleted)
                            : 0,
                        src.Bundle.FeatureRules != null
                            ? src.Bundle.FeatureRules.Count(r => !r.IsDeleted)
                            : 0
                    )
            )
            .ForMember(d => d.BundleId, opt => opt.MapFrom<EditionBundleBundleIdResolver>());

        // Edition -> EditionResponse
        CreateMap<Edition, EditionResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new EditionResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.DisplayNameEn,
                        src.DisplayNameAr,
                        src.Description,
                        src.IsSystem,
                        src.IsRetired,
                        src.CreatedByTenantId.HasValue
                            ? ctx.Mapper.Map<string>(src.CreatedByTenantId)
                            : null,
                        ctx.Mapper.Map<List<EditionFeatureDto>>(
                            src.Features.Where(ef => !ef.IsDeleted)
                        ),
                        ctx.Mapper.Map<List<EditionBundleDto>>(
                            src.Bundles != null
                                ? src.Bundles.Where(eb => !eb.IsDeleted)
                                : Enumerable.Empty<EditionBundle>()
                        ),
                        src.CreatedAt,
                        src.ModifiedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<EditionIdResolver>())
            .ForMember(d => d.CreatedByTenantId, opt => opt.MapFrom<EditionTenantIdResolver>());

        // Edition -> EditionListResponse
        CreateMap<Edition, EditionListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new EditionListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.DisplayNameEn,
                        src.DisplayNameAr,
                        src.IsSystem,
                        src.IsRetired,
                        src.Features != null ? src.Features.Count(ef => !ef.IsDeleted) : 0,
                        src.CreatedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<EditionIdResolver>());
    }
}
