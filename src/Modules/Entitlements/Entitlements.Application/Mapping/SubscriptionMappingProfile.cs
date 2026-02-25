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
                        src.Edition.Name, // Navigates to Edition properties
                        src.Type.ToString(),
                        src.Status.ToString(),
                        src.StartDate,
                        src.EndDate,
                        src.CreatedAt,
                        src.ModifiedAt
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
                        src.Edition.Name, // Navigates to Edition properties
                        src.Type.ToString(),
                        src.Status.ToString(),
                        src.StartDate,
                        src.CreatedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<SubscriptionIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<SubscriptionTenantIdResolver>())
            .ForMember(d => d.EditionId, opt => opt.MapFrom<SubscriptionEditionIdResolver>());
    }
}
