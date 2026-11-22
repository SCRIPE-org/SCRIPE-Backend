// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.ChangeEdition;

// CHANGE EDITION HANDLER
/// <summary>Handler for ChangeEditionCommand â€ swaps the base edition.</summary>
/// <summary>
/// Represents the ChangeEditionCommandHandler type.
/// </summary>
public sealed class ChangeEditionCommandHandler : IRequestHandler<ChangeEditionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionConstraintValidator _constraintValidator;
    private readonly ITenantHierarchyService _hierarchyService;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantResourceCountProvider _resourceCountProvider;
    private readonly ITrialSnapshotRepository _snapshotRepo;
    private readonly IDowngradeImpactValidator _downgradeValidator;
    private readonly IOverflowPolicyExecutor _overflowExecutor;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ICurrencyExchangeService _currencyExchange;
    private readonly ILogger<ChangeEditionCommandHandler> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public ChangeEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ITenantHierarchyService hierarchyService,
        ICurrentUser currentUser,
        ITenantResourceCountProvider resourceCountProvider,
        ITrialSnapshotRepository snapshotRepo,
        IDowngradeImpactValidator downgradeValidator,
        IOverflowPolicyExecutor overflowExecutor,
        ISubscriptionPricingService pricingService,
        IEditionPromotionRepository promoRepo,
        IFeatureOverrideRepository overrideRepo,
        ICurrencyExchangeService currencyExchange,
        ILogger<ChangeEditionCommandHandler> logger,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _constraintValidator = constraintValidator;
        _hierarchyService = hierarchyService;
        _currentUser = currentUser;
        _resourceCountProvider = resourceCountProvider;
        _snapshotRepo = snapshotRepo;
        _downgradeValidator = downgradeValidator;
        _overflowExecutor = overflowExecutor;
        _pricingService = pricingService;
        _promoRepo = promoRepo;
        _overrideRepo = overrideRepo;
        _currencyExchange = currencyExchange;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(ChangeEditionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedNewEditionId = _idEncryption.TryDecrypt(request.NewEditionId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedNewEditionId is null
            || decryptedNewEditionId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");
        var tenantId = decryptedTenantId.Value;
        var newEditionId = decryptedNewEditionId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        // Validate new edition
        var newEdition = await _editionRepo.GetByIdAsync(newEditionId, ct);
        if (newEdition == null || newEdition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (newEdition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        if (newEdition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        var finalType = newEdition.IsFree ? SubscriptionType.Free : request.NewType;

        // ── Billing Type Validation (per-edition controls) ──
        // Skip for free editions — they don't use billing type controls
        if (!newEdition.IsFree)
        {
            var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
                newEdition,
                finalType
            );
            if (billingTypeError != null)
                return billingTypeError;
        }

        // Ã¢â€ â‚¬Ã¢â€ â‚¬ Downgrade Pre-Validation Ã¢â€ â‚¬Ã¢â€ â‚¬
        // Compare current resource counts against the new edition's limits.
        var impact = await _downgradeValidator.ValidateAsync(tenantId, newEditionId, ct);
        if (impact.HasOverflow)
        {
            if (newEdition.OverflowPolicy == OverflowPolicy.Block)
            {
                // Block mode: reject the change (original behavior)
                var overflowDetails = string.Join(
                    "; ",
                    impact.Overflows.Select(o =>
                        $"{_l.Entity(o.ResourceType)}: {o.CurrentCount}/{o.NewLimit}"
                    )
                );
                return Error.Validation(
                    ErrorCodes.DowngradeOverflow,
                    _l["subscription.downgradeOverflow", new { details = overflowDetails }]
                );
            }

            // Auto-execute the overflow policy (SoftDeactivate or GracefulFreeze)
            await _overflowExecutor.ExecuteAsync(tenantId, impact, newEdition.OverflowPolicy, ct);
        }

        // Find current base subscription (may be null after cancel/expiry)
        var currentBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);

        // GAP-M7 FIX: Also check for PendingPayment subscriptions to prevent double-activation.
        // If a user was in checkout for edition A and admin changes to edition B, the old
        // pending-payment subscription must be canceled now — otherwise the webhook would
        // activate edition A after the user is already on edition B.
        var pendingPayment = await _subscriptionRepo.GetPendingPaymentBaseAsync(tenantId, ct);
        if (pendingPayment != null && (currentBase == null || pendingPayment.Id != currentBase.Id))
        {
            pendingPayment.Status = SubscriptionStatus.Canceled;
            pendingPayment.IsActive = false;
            pendingPayment.EndDate = DateTime.UtcNow;
            _logger.LogWarning(
                "GAP-M7: Canceled PendingPayment subscription {SubId} for tenant {TenantId} due to edition change.",
                pendingPayment.Id,
                tenantId
            );
        }

        // ─── Trial-once-per-edition validation ───
        if (finalType == SubscriptionType.Trial)
        {
            var history = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            var alreadyTrialed = history.Any(s =>
                s.EditionId == newEditionId && s.Type == SubscriptionType.Trial
            );
            if (alreadyTrialed)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "This tenant has already used a trial for this edition."
                );
        }

        // Child <= Parent Constraint Logic
        var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(tenantId, ct);
        var constraintResult = await _constraintValidator.ValidateEditionAssignmentAsync(
            parentTenantId,
            newEditionId,
            ct
        );
        if (constraintResult.IsFailure)
            return constraintResult.Error;

        // If there IS an active subscription, validate it and cancel it
        if (currentBase != null)
        {
            if (currentBase.EditionId == newEditionId)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["subscription.alreadyOnEdition"]
                );

            // Cancel old subscription
            var trackedOld = await _subscriptionRepo.GetByIdAsync(currentBase.Id, ct);
            if (trackedOld != null)
            {
                // B6: Track pro-rata refund on old sub for audit trail
                var originalEndDate = trackedOld.EndDate;
                trackedOld.Status = SubscriptionStatus.Canceled;
                trackedOld.IsActive = false;
                trackedOld.EndDate = DateTime.UtcNow;
                trackedOld.RefundType = RefundType.ProRata;
                trackedOld.RefundedAt = DateTime.UtcNow;
                trackedOld.RefundReason = "Plan changed to new edition.";
                trackedOld.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                    trackedOld,
                    RefundType.ProRata,
                    null,
                    originalEndDate
                );
            }

            // ── GAP-M4 FIX: Selective override cleanup ──────────────────────────
            // OLD behavior: SoftDeleteByTenantAsync nuked ALL overrides including
            //              custom sales deals for features shared by both editions.
            // NEW behavior: Only delete overrides for features that don't carry over.
            //              Overrides for features in BOTH editions are preserved.
            var oldEditionWithFeatures = await _editionRepo.GetWithFeaturesAsync(
                currentBase.EditionId,
                ct
            );
            var newEditionWithFeatures = await _editionRepo.GetWithFeaturesAsync(newEditionId, ct);

            var oldFeatureIds =
                oldEditionWithFeatures
                    ?.Features.Where(f => !f.IsDeleted)
                    .Select(f => f.FeatureId)
                    .ToHashSet()
                ?? new HashSet<Guid>();

            var newFeatureIds =
                newEditionWithFeatures
                    ?.Features.Where(f => !f.IsDeleted)
                    .Select(f => f.FeatureId)
                    .ToHashSet()
                ?? new HashSet<Guid>();

            // Only clean overrides for features in OLD edition NOT in NEW edition
            var featureIdsToClean = oldFeatureIds.Except(newFeatureIds).ToHashSet();

            if (featureIdsToClean.Count > 0)
                await _overrideRepo.SoftDeleteByTenantAndFeaturesAsync(
                    tenantId,
                    featureIdsToClean,
                    ct
                );
            // Overrides for shared features are preserved ✅
            // ────────────────────────────────────────────────────────────────────

            // ── IMPORTANT: Flush soft-delete to DB so pricing query sees updated state ──
            await _unitOfWork.SaveChangesAsync(ct);
        }
        // If no active subscription (e.g. after cancel), we just assign a fresh one

        // Ã¢â€ â‚¬Ã¢â€ â‚¬ AUTO-CALCULATE EndDate for the new plan Ã¢â€ â‚¬Ã¢â€ â‚¬
        var calculatedEndDate = SubscriptionDateHelper.CalculateEndDate(
            finalType,
            trialDurationDays: newEdition.TrialDurationDays
        );

        // Ã¢â€ â‚¬Ã¢â€ â‚¬ CALCULATE PRICING (after override cleanup so stale overrides don't leak) Ã¢â€ â‚¬Ã¢â€ â‚¬
        var effectiveCurrency =
            request.Currency ?? currentBase?.Currency ?? Core.Domain.Enums.Currency.USD;
        var pricing = await _pricingService.CalculateAsync(
            newEditionId,
            effectiveCurrency,
            finalType,
            tenantId,
            ct
        );

        // Ã¢â€â‚¬Ã¢â€â‚¬ APPLY PROMOTION (by ID or by PromoCode) Ã¢â€â‚¬Ã¢â€â‚¬
        Guid? appliedPromoId = null;
        string? appliedPromotionName = null;
        decimal promoDiscount = 0;

        EditionPromotion? promo = null;

        // Path 1: PromotionId provided (auto-applied from dropdown)
        if (!string.IsNullOrWhiteSpace(request.PromotionId))
        {
            var decryptedPromoId = _idEncryption.TryDecrypt(request.PromotionId);
            if (decryptedPromoId is not null && decryptedPromoId != Guid.Empty)
                promo = await _promoRepo.GetByIdAsync(decryptedPromoId.Value, ct);
            if (promo == null || promo.IsDeleted || !promo.IsActive)
                return Error.Validation("INVALID_PROMOTION", "Invalid or inactive promotion.");

            // Validate promo code if the promotion requires one
            if (promo.RequiresCode)
            {
                // When admin selected promotion by ID, auto-resolve code from entity.
                // Only require manual code entry when no PromotionId was given (Path 2).
                var effectiveCode = !string.IsNullOrWhiteSpace(request.PromoCode)
                    ? request.PromoCode
                    : promo.PromoCode; // Auto-resolve from entity

                if (string.IsNullOrWhiteSpace(effectiveCode))
                    return Error.Validation(
                        "PROMO_CODE_REQUIRED",
                        "This promotion requires a promo code."
                    );
                if (
                    !string.Equals(
                        promo.PromoCode,
                        effectiveCode.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    return Error.Validation(
                        "INVALID_PROMO_CODE",
                        "The promo code entered is incorrect."
                    );
            }
        }
        // Path 2: PromoCode provided (manual entry)
        else if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            promo = await _promoRepo.GetByPromoCodeAsync(newEditionId, request.PromoCode, ct);
            if (promo == null)
                return Error.Validation("INVALID_PROMO_CODE", "Invalid or expired promo code.");
        }

        if (promo != null)
        {
            var now = DateTime.UtcNow;
            if (promo.ValidFrom.HasValue && now < promo.ValidFrom.Value)
                return Error.Validation("PROMO_NOT_STARTED", "This promotion has not started yet.");
            if (promo.ValidUntil.HasValue && now > promo.ValidUntil.Value)
                return Error.Validation("PROMO_EXPIRED", "This promotion has expired.");
            if (
                promo.MaxRedemptions.HasValue
                && promo.CurrentRedemptions >= promo.MaxRedemptions.Value
            )
                return Error.Validation(
                    "PROMO_LIMIT_REACHED",
                    "Promotion redemption limit reached."
                );
            if (promo.ApplicableCycle.HasValue)
            {
                var subBillingCycle = finalType switch
                {
                    SubscriptionType.Monthly => BillingCycle.Monthly,
                    SubscriptionType.Yearly => BillingCycle.Yearly,
                    SubscriptionType.Lifetime => BillingCycle.Lifetime,
                    SubscriptionType.Free => BillingCycle.Lifetime,
                    _ => (BillingCycle?)null,
                };
                if (subBillingCycle != promo.ApplicableCycle.Value)
                    return Error.Validation(
                        "PROMO_CYCLE_MISMATCH",
                        $"This promotion only applies to {promo.ApplicableCycle} subscriptions."
                    );
            }

            if (promo.FirstTimeOnly) // B8: single query for both checks
            {
                var promoHistory = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);

                if (promo.FirstTimeOnly)
                {
                    var hasPriorSub = promoHistory.Any(s => s.EditionId == newEditionId);
                    if (hasPriorSub)
                        return Error.Validation(
                            "PROMO_FIRST_TIME_ONLY",
                            "This promotion is only available for first-time subscribers to this edition."
                        );
                }

                var alreadyUsed = promoHistory.Any(s => s.AppliedPromotionId == promo.Id);
                if (alreadyUsed)
                    return Error.Validation(
                        "PROMO_ALREADY_USED",
                        "This promotion has already been used on this tenant."
                    );
            }

            // A2: Calculate discount â€ convert FixedAmount from promo currency to subscription currency
            if (promo.Type == PromotionType.Percentage)
            {
                promoDiscount = pricing.TotalAmount * (promo.DiscountValue / 100m);
            }
            else // FixedAmount
            {
                var promoAmount = promo.DiscountValue;
                if (
                    promo.DiscountCurrency.HasValue
                    && promo.DiscountCurrency.Value != pricing.Currency
                )
                {
                    promoAmount = await _currencyExchange.ConvertAsync(
                        promo.DiscountValue,
                        promo.DiscountCurrency.Value,
                        pricing.Currency
                    );
                }
                promoDiscount = Math.Min(promoAmount, pricing.TotalAmount);
            }

            promoDiscount = Math.Round(promoDiscount, 2);
            appliedPromoId = promo.Id;
            appliedPromotionName = promo.Name;
            promo.CurrentRedemptions++;
        }

        var newSubscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = newEditionId,
            Type = finalType,
            Status = finalType switch
            {
                SubscriptionType.Trial => SubscriptionStatus.Trialing,
                // Free editions or admin-bypassed are immediately Active
                _ when pricing.TotalAmount <= 0 || request.SkipPayment => SubscriptionStatus.Active,
                // Paid plans require payment confirmation before activation
                _ => SubscriptionStatus.PendingPayment,
            },
            StartDate = DateTime.UtcNow,
            EndDate = calculatedEndDate,
            TrialEndsAt = finalType == SubscriptionType.Trial ? calculatedEndDate : null,
            GracePeriodEndsAt =
                calculatedEndDate.HasValue && newEdition.GracePeriodDays > 0
                    ? calculatedEndDate.Value.AddDays(newEdition.GracePeriodDays)
                    : null,
            IsActive =
                finalType == SubscriptionType.Trial
                || pricing.TotalAmount <= 0
                || request.SkipPayment,
            // Ã¢â€â‚¬Ã¢â€â‚¬ Pricing fields Ã¢â€â‚¬Ã¢â€â‚¬
            Currency = pricing.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = pricing.TotalAmount - promoDiscount,
            TotalAmountUsd = pricing.TotalAmountUsd - (promoDiscount * pricing.ExchangeRateToUsd),
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
            // Ã¢â€â‚¬Ã¢â€â‚¬ Promotion tracking Ã¢â€â‚¬Ã¢â€â‚¬
            AppliedPromotionId = appliedPromoId,
            AppliedPromoCode = promo?.PromoCode,
            AppliedPromotionName = appliedPromotionName,
            PromotionDiscount = promoDiscount,
            // A1: Track when promo expires (based on DurationDays)
            PromotionExpiresAt =
                promo != null && promo.DurationDays > 0
                    ? DateTime.UtcNow.AddDays(promo.DurationDays)
                    : null,
            ExpiryBehavior = request.ExpiryBehavior, // G3: use caller-specified expiry behavior
        };

        await _subscriptionRepo.AddAsync(newSubscription, ct);

        // Capture trial snapshot for overflow detection on trial expiry
        if (finalType == SubscriptionType.Trial)
        {
            var snapshot = new TrialSnapshot
            {
                Id = Guid.NewGuid(),
                SubscriptionId = newSubscription.Id,
                TenantId = tenantId,
                AdminCount = await _resourceCountProvider.GetAdminCountAsync(tenantId, ct),
                RoleCount = await _resourceCountProvider.GetRoleCountAsync(tenantId, ct),
                SubTenantCount = await _resourceCountProvider.GetSubTenantCountAsync(tenantId, ct),
                UserGroupCount = await _resourceCountProvider.GetUserGroupCountAsync(tenantId, ct),
                CapturedAt = DateTime.UtcNow,
            };
            await _snapshotRepo.AddAsync(snapshot, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache
        _featureCache.InvalidateTenant(tenantId);

        // Publish event to sync permissions â€ ONLY if subscription is immediately active
        // PendingPayment subscriptions will get their permissions granted via webhook after payment
        var effectiveFeatures = new Dictionary<string, string>();
        if (newSubscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing)
        {
            var newEditionWithFeatures = await _editionRepo.GetWithFeaturesAsync(newEdition.Id, ct);
            var editionFeatures = newEditionWithFeatures?.Features ?? new List<EditionFeature>();
            foreach (var ef in editionFeatures)
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }

            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: tenantId,
                        EditionId: newEdition.Id,
                        EditionName: newEdition.Name,
                        EndDate: newSubscription.EndDate,
                        EffectiveFeatures: effectiveFeatures,
                        AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                        BundleExpansions: null
                    )
                ),
                ct
            );
        }

        // If there was no active subscription (reassigning after cancel/expiry),
        // publish a Resume event to reactivate the tenant and all its admins
        // C-1 FIX: ONLY if the new subscription is immediately active (not PendingPayment)
        if (
            currentBase == null
            && newSubscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
        )
        {
            await _publisher.Publish(
                new DomainEventNotification<SubscriptionResumedEvent>(
                    new SubscriptionResumedEvent(TenantId: tenantId)
                ),
                ct
            );
        }

        // VEN-01B: quota provisioning removed from this handler. It now rides the
        // SubscriptionChangedEvent published above, handled by SubscriptionQuotaProvisioningHandler,
        // so every lifecycle path provisions instead of only the five that remembered to call it.

        return Result.Success();
    }
}
