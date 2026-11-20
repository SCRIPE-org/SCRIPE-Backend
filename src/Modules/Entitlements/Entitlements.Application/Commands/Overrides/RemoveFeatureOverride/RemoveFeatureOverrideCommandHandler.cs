using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;

/// <summary>Handler for RemoveFeatureOverrideCommand.</summary>
/// <summary>
/// Represents the RemoveFeatureOverrideCommandHandler type.
/// </summary>
public sealed class RemoveFeatureOverrideCommandHandler
    : IRequestHandler<RemoveFeatureOverrideCommand, Result>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly ISender _mediator;
    private readonly IQuotaCounterProvisioner? _quotaProvisioner;
    private readonly ITenantHierarchyService? _hierarchyService;
    private readonly IEditionRepository? _editionRepo;

    public RemoveFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        ISender mediator,
        IQuotaCounterProvisioner? quotaProvisioner = null,
        ITenantHierarchyService? hierarchyService = null,
        IEditionRepository? editionRepo = null
    )
    {
        _overrideRepo = overrideRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _mediator = mediator;
        _quotaProvisioner = quotaProvisioner;
        _hierarchyService = hierarchyService;
        _editionRepo = editionRepo;
    }

    public async Task<Result> Handle(RemoveFeatureOverrideCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedFeatureId = _idEncryption.TryDecrypt(request.FeatureId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedFeatureId is null
            || decryptedFeatureId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        var tenantId = decryptedTenantId.Value;

        var featureId = decryptedFeatureId.Value;

        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(
            tenantId,
            featureId,
            false,
            ct
        );
        if (existing == null)
            return Error.NotFound(ErrorCodes.NotFound, "Override not found.");

        // Get tracked entity (with its CostAdjustment loaded)
        var tracked = await _overrideRepo.GetTrackedByIdAsync(existing.Id, false, ct);
        if (tracked != null)
        {
            // Soft-delete the override
            tracked.IsDeleted = true;
            tracked.DeletedAt = DateTime.UtcNow;

            // Cascade soft-delete the linked CostAdjustment (if any)
            // This ensures CalculateAsync won't pick up a ghost cost for a deleted override
            if (tracked.CostAdjustment != null && !tracked.CostAdjustment.IsDeleted)
            {
                tracked.CostAdjustment.IsDeleted = true;
                tracked.CostAdjustment.DeletedAt = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        // GAP-L6 FIX: If this is a boolean feature, removing the override changes
        // the effective feature state back to the edition default — resync permissions.
        // If numeric, re-provision QuotaCounter limits so Edition + remaining overrides apply cleanly.
        var feature = await _featureRepo.GetByIdAsync(featureId, ct);
        if (feature?.ValueType == FeatureValueType.Boolean)
            await _mediator.Send(new ResyncTenantPermissionsCommand(request.TenantId), ct);
        else if (feature?.ValueType == FeatureValueType.Numeric)
            await EffectiveFeatureMapBuilder.SyncNumericQuotaCountersAsync(
                tenantId,
                _subscriptionRepo,
                _overrideRepo,
                _quotaProvisioner,
                _editionRepo,
                _hierarchyService,
                new Dictionary<Guid, string> { [feature.Id] = feature.Name },
                excludeOverrideFeatureId: featureId,
                allFeatures: [feature],
                ct: ct
            );

        // Recalculate subscription pricing (cost adjustment was just removed)
        await RecalculateSubscriptionAsync(tenantId, ct);

        return Result.Success();
    }

    /// <summary>Recalculate the active subscription's totals after an override change.</summary>
    private async Task RecalculateSubscriptionAsync(Guid tenantId, CancellationToken ct)
    {
        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return;

        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            subscription.Type,
            tenantId,
            ct
        );

        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked != null)
        {
            tracked.AdjustmentAmount = pricing.AdjustmentAmount;
            tracked.ExchangeRateToUsd = pricing.ExchangeRateToUsd; // A5: use fresh exchange rate
            tracked.TotalAmount = Math.Max(0, pricing.TotalAmount - tracked.PromotionDiscount);
            tracked.TotalAmountUsd = Math.Round(tracked.TotalAmount * pricing.ExchangeRateToUsd, 2);
            await _unitOfWork.SaveChangesAsync(ct);
        }
    }
}
