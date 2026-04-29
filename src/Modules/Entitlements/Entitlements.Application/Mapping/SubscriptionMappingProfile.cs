using AutoMapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// AutoMapper profile for TenantSubscription entity mappings.
/// </summary>
public class SubscriptionMappingProfile : Profile
{
    public SubscriptionMappingProfile()
    {
        // TenantSubscription -> SubscriptionResponse
        CreateMap<TenantSubscription, SubscriptionResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new SubscriptionResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        ctx.Mapper.Map<string>(src.TenantId),
                        ctx.Mapper.Map<string>(src.EditionId),
                        src.Edition?.Name ?? "[Deleted Edition]",
                        src.Type.ToString(),
                        src.Status.ToString(),
                        src.StartDate,
                        src.EndDate,
                        src.TrialEndsAt,
                        src.GracePeriodEndsAt,
                        src.ExpiryBehavior.ToString(),
                        src.Edition?.FallbackEdition != null
                            ? src.Edition.FallbackEdition.Name
                            : null,
                        src.DowngradedFromEditionId.HasValue,
                        src.DowngradedFromEdition?.Name,
                        src.DowngradedFromType?.ToString(),
                        src.DowngradedAt,
                        src.CreatedAt,
                        src.ModifiedAt,
                        // ── Pricing ──
                        src.Currency.ToString(),
                        src.BaseAmount,
                        src.AdjustmentAmount,
                        src.TotalAmount,
                        src.TotalAmountUsd,
                        src.ExchangeRateToUsd,
                        // ── Promotion ──
                        src.AppliedPromotionName,
                        src.PromotionDiscount,
                        // ── Refund ──
                        src.RefundType.ToString(),
                        src.RefundAmount,
                        src.RefundedAt,
                        src.RefundReason,
                        // ── Stripe ──
                        src.GatewayCustomerId,
                        src.GatewaySubscriptionId
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<SubscriptionIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<SubscriptionTenantIdResolver>())
            .ForMember(d => d.EditionId, opt => opt.MapFrom<SubscriptionEditionIdResolver>());

        // TenantSubscription -> SubscriptionListResponse
        CreateMap<TenantSubscription, SubscriptionListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new SubscriptionListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        ctx.Mapper.Map<string>(src.TenantId),
                        ctx.Mapper.Map<string>(src.EditionId),
                        src.Edition?.Name ?? "[Deleted Edition]",
                        src.Type.ToString(),
                        src.Status.ToString(),
                        src.StartDate,
                        src.EndDate,
                        src.ExpiryBehavior.ToString(),
                        src.Edition?.FallbackEdition != null
                            ? src.Edition.FallbackEdition.Name
                            : null,
                        src.DowngradedFromEditionId.HasValue,
                        src.DowngradedFromEdition?.Name,
                        src.DowngradedFromType?.ToString(),
                        src.DowngradedAt,
                        src.CreatedAt,
                        // ── Pricing ──
                        src.Currency.ToString(),
                        src.BaseAmount,
                        src.AdjustmentAmount,
                        src.TotalAmount,
                        src.TotalAmountUsd,
                        src.ExchangeRateToUsd, // C4: was missing from list mapping
                                               // ── Promotion ──
                        src.AppliedPromotionName,
                        src.PromotionDiscount,
                        // ── Refund ──
                        src.RefundType.ToString(),
                        src.RefundAmount,
                        src.RefundedAt,
                        src.RefundReason,
                        // ── Stripe ──
                        src.GatewayCustomerId,
                        src.GatewaySubscriptionId
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<SubscriptionIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<SubscriptionTenantIdResolver>())
            .ForMember(d => d.EditionId, opt => opt.MapFrom<SubscriptionEditionIdResolver>());
    }
}
