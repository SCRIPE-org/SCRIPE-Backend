using Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantPlans.GetTenantPlanById;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// GET TENANT PLAN BY ID
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantPlanById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantPlanByIdQueryHandler
    : IRequestHandler<GetTenantPlanByIdQuery, Result<TenantPlanResponse>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IUserSubscriptionRepository _subs;
    private readonly IIdEncryptionService _enc;
    private readonly ILocalizer _l;

    public GetTenantPlanByIdQueryHandler(
        ITenantPlanRepository plans,
        IUserSubscriptionRepository subs,
        IIdEncryptionService enc,
        ILocalizer localizer
    )
    {
        _plans = plans;
        _subs = subs;
        _enc = enc;
        _l = localizer;
    }

    public async Task<Result<TenantPlanResponse>> Handle(
        GetTenantPlanByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedId is null || decryptedId == Guid.Empty ||
            decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid plan or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var plan = await _plans.GetWithFeaturesAndPricesAsync(id, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        var activeCount = await _subs.CountActiveByPlanAsync(id, ct);

        return MapToResponse(plan, activeCount);
    }

    private TenantPlanResponse MapToResponse(TenantPlan plan, int activeCount) =>
        new(
            Id: _enc.Encrypt(plan.Id),
            TenantId: _enc.Encrypt(plan.TenantId),
            Name: plan.Name,
            DisplayNameEn: plan.DisplayNameEn,
            DisplayNameAr: plan.DisplayNameAr,
            Description: plan.Description,
            Tagline: plan.Tagline,
            Status: plan.Status.ToString(),
            IsActive: plan.IsActive,
            IsPublic: plan.IsPublic,
            IsRetired: plan.IsRetired,
            SortOrder: plan.SortOrder,
            BadgeText: plan.BadgeText,
            Color: plan.Color,
            IconName: plan.IconName,
            MaxSubscribers: plan.MaxSubscribers,
            MaxUsers: plan.MaxUsers,
            AllowMonthly: plan.AllowMonthly,
            AllowYearly: plan.AllowYearly,
            AllowLifetime: plan.AllowLifetime,
            AllowTrial: plan.AllowTrial,
            IsSelfServiceEnabled: plan.IsSelfServiceEnabled,
            IsContactSalesOnly: plan.IsContactSalesOnly,
            TrialDays: plan.TrialDays,
            GracePeriodDays: plan.GracePeriodDays,
            FallbackPlanId: plan.FallbackPlanId != null ? _enc.Encrypt(plan.FallbackPlanId.Value) : null,
            TierLevel: plan.TierLevel,
            CurrentVersion: plan.CurrentVersion,
            ActiveSubscriberCount: activeCount,
            CreatedAt: plan.CreatedAt,
            UpdatedAt: plan.ModifiedAt,
            Features: plan.Features.Select(f => new TenantPlanFeatureResponse(
                Id: _enc.Encrypt(f.Id),
                FeatureDefinitionId: _enc.Encrypt(f.TenantFeatureDefinitionId),
                Key: f.TenantFeatureDefinition?.Key ?? string.Empty,
                Value: f.Value,
                ValueType: f.TenantFeatureDefinition?.ValueType.ToString() ?? "Boolean",
                DisplayNameEn: f.TenantFeatureDefinition?.DisplayNameEn,
                DisplayNameAr: f.TenantFeatureDefinition?.DisplayNameAr,
                Category: f.TenantFeatureDefinition?.Category
            )).ToList(),
            Prices: plan.Prices.Select(p => new TenantPlanPriceResponse(
                Id: _enc.Encrypt(p.Id),
                Currency: p.Currency,
                BillingCycle: p.BillingCycle.ToString(),
                Amount: p.Amount
            )).ToList(),
            Versions: plan.Versions
                .OrderByDescending(v => v.VersionNumber)
                .Select(v => new TenantPlanVersionResponse(
                    Id: _enc.Encrypt(v.Id),
                    VersionNumber: v.VersionNumber,
                    ChangeNotes: v.ChangeNotes,
                    FeatureValuesJson: v.FeatureValuesJson ?? "",
                    PricingSnapshotJson: v.PricingSnapshotJson,
                    Status: v.Status.ToString(),
                    PublishedAt: v.PublishedAt,
                    PublishedBy: v.PublishedBy?.ToString(),
                    CreatedAt: v.CreatedAt
                )).ToList()
        );
}
