using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for SetFeatureOverrideCommand — upserts a tenant feature override.</summary>
public sealed class SetFeatureOverrideCommandHandler
    : ICommandHandler<SetFeatureOverrideCommand, string>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;

    public SetFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService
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
    }

    public async Task<Result<string>> Handle(
        SetFeatureOverrideCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);

        if (tenantId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        // Validate feature exists
        var feature = await _featureRepo.GetByIdAsync(featureId, ct);
        if (feature == null || feature.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        // Validate value against feature type
        var validationError = ValidateValue(request.Value, feature.ValueType);
        if (validationError != null)
            return Error.Validation(ErrorCodes.ValidationFailed, validationError);

        // ── Check for existing override (including soft-deleted for upsert/undelete) ──
        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(
            tenantId, featureId, includeDeleted: true, ct
        );

        if (existing != null)
        {
            // Get a TRACKED entity — must include deleted since the record may be soft-deleted
            var tracked = await _overrideRepo.GetTrackedByIdAsync(
                existing.Id, includeDeleted: true, ct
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
            _featureCache.InvalidateTenant(tenantId);

            // Recalculate subscription pricing (override may have a cost adjustment)
            await RecalculateSubscriptionAsync(tenantId, ct);

            return _idEncryption.Encrypt(existing.Id);
        }

        // ── Create brand-new override ──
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

        _featureCache.InvalidateTenant(tenantId);

        // Recalculate subscription pricing
        await RecalculateSubscriptionAsync(tenantId, ct);

        return _idEncryption.Encrypt(newOverride.Id);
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

/// <summary>Handler for RemoveFeatureOverrideCommand.</summary>
public sealed class RemoveFeatureOverrideCommandHandler
    : ICommandHandler<RemoveFeatureOverrideCommand>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;

    public RemoveFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService
    )
    {
        _overrideRepo = overrideRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
    }

    public async Task<Result> Handle(RemoveFeatureOverrideCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);

        if (tenantId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(
            tenantId, featureId, false, ct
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
