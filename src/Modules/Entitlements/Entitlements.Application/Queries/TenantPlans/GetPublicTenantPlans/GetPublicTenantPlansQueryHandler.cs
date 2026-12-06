using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;

/// <summary>
/// Handler for GetPublicTenantPlansQuery.
/// Resolves tenant by code (cross-module via ITenantInfoResolver),
/// then returns only published, public, active plans with features and prices.
///
/// SECURITY: No auth required. Returns only public-safe data.
/// No encrypted IDs, no audit fields, no subscriber counts.
/// </summary>
public sealed class GetPublicTenantPlansQueryHandler
    : IRequestHandler<GetPublicTenantPlansQuery, Result<PublicTenantPlansPageResponse>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly ITenantInfoResolver _tenantInfo;
    private readonly IIdEncryptionService _enc;
    private readonly IRlsElevationScope? _rlsElevation;

    public GetPublicTenantPlansQueryHandler(
        ITenantPlanRepository plans,
        ITenantInfoResolver tenantInfo,
        IIdEncryptionService enc,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _plans = plans;
        _tenantInfo = tenantInfo;
        _enc = enc;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<PublicTenantPlansPageResponse>> Handle(
        GetPublicTenantPlansQuery request,
        CancellationToken ct
    )
    {
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            "GetPublicTenantPlansQueryHandler.Handle"
        );

        // 1. Resolve tenant by public code
        var tenantInfo = await _tenantInfo.GetByCodeAsync(request.TenantCode, ct);
        if (tenantInfo == null)
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found.");

        // 2. Get all public, active, published plans with features & prices loaded
        var plans = await _plans.GetPublicActivePlansAsync(tenantInfo.Id, ct);

        // 3. Map to public DTOs (no internal IDs exposed except encrypted plan ID)
        var isArabic = request.Language.Equals("ar", StringComparison.OrdinalIgnoreCase);

        var planResponses = plans
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.TierLevel)
            .Select(p => new PublicTenantPlanResponse(
                Id: _enc.Encrypt(p.Id),
                Name: p.Name,
                DisplayName: isArabic
                    ? (p.DisplayNameAr ?? p.DisplayNameEn)
                    : (p.DisplayNameEn ?? p.Name),
                Description: p.Description,
                Tagline: p.Tagline,
                BadgeText: p.BadgeText,
                Color: p.Color,
                IconName: p.IconName,
                TierLevel: p.TierLevel,
                SortOrder: p.SortOrder,
                AllowMonthly: p.AllowMonthly,
                AllowYearly: p.AllowYearly,
                AllowLifetime: p.AllowLifetime,
                AllowTrial: p.AllowTrial,
                TrialDays: p.TrialDays,
                IsSelfServiceEnabled: p.IsSelfServiceEnabled,
                IsContactSalesOnly: p.IsContactSalesOnly,
                Features: p.Features.Select(f => new PublicPlanFeatureResponse(
                        Key: f.TenantFeatureDefinition?.Key ?? "",
                        Value: f.Value,
                        ValueType: f.TenantFeatureDefinition?.ValueType.ToString() ?? "Boolean",
                        DisplayName: isArabic
                            ? (
                                f.TenantFeatureDefinition?.DisplayNameAr
                                ?? f.TenantFeatureDefinition?.DisplayNameEn
                            )
                            : f.TenantFeatureDefinition?.DisplayNameEn
                    ))
                    .ToList(),
                Prices: p.Prices.Select(pr => new PublicPlanPriceResponse(
                        Currency: pr.Currency,
                        BillingCycle: pr.BillingCycle.ToString(),
                        Amount: pr.Amount
                    ))
                    .ToList()
            ))
            .ToList();

        var response = new PublicTenantPlansPageResponse(
            Tenant: new PublicTenantInfoResponse(tenantInfo.Name, tenantInfo.Code),
            Plans: planResponses
        );

        return response;
    }
}
