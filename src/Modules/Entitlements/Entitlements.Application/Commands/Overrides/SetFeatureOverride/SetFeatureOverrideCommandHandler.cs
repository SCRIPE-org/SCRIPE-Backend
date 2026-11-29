using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Overrides.SetFeatureOverride;

/// <summary>Handler for SetFeatureOverrideCommand — upserts a tenant feature override.</summary>
/// <summary>
/// Represents the SetFeatureOverrideCommandHandler type.
/// </summary>
public sealed class SetFeatureOverrideCommandHandler
    : IRequestHandler<SetFeatureOverrideCommand, Result<string>>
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

    public SetFeatureOverrideCommandHandler(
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

    public async Task<Result<string>> Handle(
        SetFeatureOverrideCommand request,
        CancellationToken ct
    )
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

        // Validate feature exists
        var feature = await _featureRepo.GetByIdAsync(featureId, ct);
        if (feature == null || feature.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        // Validate value against feature type
        var validationError = ValidateValue(request.Value, feature.ValueType);
        if (validationError != null)
            return Error.Validation(ErrorCodes.ValidationFailed, validationError);

        // â”€â”€ Check for existing override (including soft-deleted for upsert/undelete) â”€â”€
        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(
            tenantId,
            featureId,
            includeDeleted: true,
            ct
        );

        if (existing != null)
        {
            // Get a TRACKED entity — must include deleted since the record may be soft-deleted
            var tracked = await _overrideRepo.GetTrackedByIdAsync(
                existing.Id,
                includeDeleted: true,
                ct
            );

            if (tracked != null)
            {
                tracked.Value = request.Value;
                tracked.Reason = request.Reason;
                tracked.IsActive = true;

                // Undelete if it was previously soft-deleted (the key fix for the unique constraint bug)
                if (tracked.IsDeleted)
                {
                    tracked.IsDeleted = false;
                    tracked.DeletedAt = null;
                }

                // Also undelete the linked CostAdjustment if it exists
                // (it was cascade-soft-deleted when the override was removed)
                if (tracked.CostAdjustment != null && tracked.CostAdjustment.IsDeleted)
                {
                    tracked.CostAdjustment.IsDeleted = false;
                    tracked.CostAdjustment.DeletedAt = null;
                }
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await SyncPostOverrideChangeAsync(
                tenantId,
                request.TenantId,
                feature,
                request.Value,
                ct
            );

            return _idEncryption.Encrypt(existing.Id);
        }

        // â”€â”€ Create brand-new override â”€â”€
        var newOverride = new TenantFeatureOverride
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = featureId,
            Value = request.Value,
            Reason = request.Reason,
            IsActive = true,
        };

        await _overrideRepo.AddAsync(newOverride, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await SyncPostOverrideChangeAsync(tenantId, request.TenantId, feature, request.Value, ct);

        return _idEncryption.Encrypt(newOverride.Id);
    }

    /// <summary>
    /// Invalidates tenant feature caches, resyncs Boolean-gated permissions or Numeric quota
    /// counters, and recalculates active subscription pricing after an override upsert.
    /// </summary>
    private async Task SyncPostOverrideChangeAsync(
        Guid tenantId,
        string requestTenantId,
        Feature feature,
        string overrideValue,
        CancellationToken ct
    )
    {
        _featureCache.InvalidateTenant(tenantId);

        // GAP-L6 FIX: Boolean feature overrides gate permissions — resync TenantPermissions
        // so the permission pool immediately reflects the new feature state.
        if (feature.ValueType == FeatureValueType.Boolean)
            await _mediator.Send(new ResyncTenantPermissionsCommand(requestTenantId), ct);
        else if (feature.ValueType == FeatureValueType.Numeric)
            await EffectiveFeatureMapBuilder.SyncNumericQuotaCountersAsync(
                tenantId,
                _subscriptionRepo,
                _overrideRepo,
                _quotaProvisioner,
                _editionRepo,
                _hierarchyService,
                new Dictionary<Guid, string> { [feature.Id] = feature.Name },
                new KeyValuePair<string, string>(feature.Name, overrideValue),
                allFeatures: [feature],
                ct: ct
            );

        // Recalculate subscription pricing (override may have a cost adjustment)
        await RecalculateSubscriptionAsync(tenantId, ct);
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

    private static string? ValidateValue(string value, FeatureValueType valueType)
    {
        return valueType switch
        {
            FeatureValueType.Boolean when value is not ("true" or "false") =>
                "Boolean values must be 'true' or 'false'.",
            FeatureValueType.Numeric when !int.TryParse(value, out _) =>
                "Numeric values must be valid integers.",
            _ => null,
        };
    }
}
