using AutoMapper;
using Core.Domain.Enums;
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
                        src.Feature.ValueType.ToString(),
                        src.Feature.Category,
                        src.Feature.SortOrder,
                        src.Feature.DisplayNameEn,
                        src.Feature.DisplayNameAr
                    )
            )
            .ForMember(d => d.FeatureId, opt => opt.MapFrom<EditionFeatureFeatureIdResolver>());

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
                        src.Tagline,
                        src.RecommendationLabels,
                        src.IsSystem,
                        src.IsRetired,
                        src.CreatedByTenantId.HasValue
                            ? ctx.Mapper.Map<string>(src.CreatedByTenantId)
                            : null,
                        src.FallbackEditionId.HasValue
                            ? ctx.Mapper.Map<string>(src.FallbackEditionId)
                            : null,
                        src.FallbackEdition != null ? src.FallbackEdition.Name : null,
                        src.OverflowPolicy.ToString(),
                        ctx.Mapper.Map<List<EditionFeatureDto>>(
                            src.Features.Where(ef => !ef.IsDeleted)
                        ),
                        // Prices: map from navigation property (loaded by GetWithFeaturesAsync)
                        src.Prices != null
                            ? src.Prices.Select(p => new EditionPriceResponse(
                                ctx.Mapper.Map<string>(p.EditionId),
                                p.Currency.ToString(),
                                p.BillingCycle.ToString(),
                                p.Amount
                            )).ToList()
                            : new List<EditionPriceResponse>(),
                        // BaseMonthlyPriceUsd: convenience field from USD Monthly price
                        src.Prices != null
                            ? src.Prices
                                .Where(p => p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly)
                                .Select(p => (decimal?)p.Amount)
                                .FirstOrDefault()
                            : null,
                        src.CreatedAt,
                        src.ModifiedAt,
                        // ── Billing Controls ──
                        src.AllowMonthly,
                        src.AllowYearly,
                        src.AllowLifetime,
                        src.AllowTrial,
                        src.TrialDurationDays,
                        src.TrialIsFree,
                        src.TrialDiscountPercent,
                        src.GracePeriodDays,
                        src.MaxActiveSubscriptions,
                        src.TierLevel,
                        // ── Self-Service Controls ──
                        src.IsSelfServiceEnabled,
                        src.IsContactSalesOnly
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<EditionIdResolver>())
            .ForMember(d => d.CreatedByTenantId, opt => opt.MapFrom<EditionTenantIdResolver>())
            .ForMember(d => d.FallbackEditionId, opt => opt.Ignore())
            .ForMember(d => d.Prices, opt => opt.Ignore())
            .ForMember(d => d.BaseMonthlyPriceUsd, opt => opt.Ignore());

        // Edition -> EditionListResponse
        CreateMap<Edition, EditionListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new EditionListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.DisplayNameEn,
                        src.DisplayNameAr,
                        src.Tagline,
                        src.RecommendationLabels,
                        src.IsSystem,
                        src.IsRetired,
                        src.FallbackEdition != null ? src.FallbackEdition.Name : null,
                        src.Features != null
                            ? src.Features.Count(ef =>
                                !ef.IsDeleted
                                && !string.IsNullOrWhiteSpace(ef.Value)
                                && ef.Value != "false"
                                && ef.Value != "0"
                            )
                            : 0,
                        src.CreatedAt,
                        // BaseMonthlyPriceUsd: look up USD Monthly price from Prices nav
                        src.Prices != null
                            ? src
                                .Prices.Where(p =>
                                    p.Currency == Currency.USD
                                    && p.BillingCycle == BillingCycle.Monthly
                                )
                                .Select(p => (decimal?)p.Amount)
                                .FirstOrDefault()
                            : null,
                        // Billing Controls
                        src.AllowMonthly,
                        src.AllowYearly,
                        src.AllowLifetime,
                        src.AllowTrial,
                        src.TierLevel,
                        src.MaxActiveSubscriptions,
                        // Self-Service Controls
                        src.IsSelfServiceEnabled,
                        src.IsContactSalesOnly
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<EditionIdResolver>());
    }
}
