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
using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.RenewSubscription;

/// <summary>Handler for RenewSubscriptionCommand â€ extends subscription period.</summary>
/// <summary>
/// Represents the RenewSubscriptionCommandHandler type.
/// </summary>
public sealed class RenewSubscriptionCommandHandler
    : IRequestHandler<RenewSubscriptionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public RenewSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionPricingService pricingService,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _pricingService = pricingService;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(RenewSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        Guid renewedId = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var keyBytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(
                    $"{tenantId:N}:subscriptions.renew:{request.IdempotencyKey.Trim()}"
                )
            );
            renewedId = new Guid(keyBytes.AsSpan(0, 16));
            var existingRenewal = await _subscriptionRepo.GetByIdAsync(renewedId, ct);
            if (
                existingRenewal is not null
                && !existingRenewal.IsDeleted
                && existingRenewal.TenantId == tenantId
            )
            {
                if (existingRenewal.Type != request.NewType)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay();
            }
        }

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Can only renew Active or Trialing subscriptions
        if (
            subscription.Status != SubscriptionStatus.Active
            && subscription.Status != SubscriptionStatus.Trialing
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotRenewInactive"]
            );

        // B1: Validate the new billing type is allowed by the edition
        var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
        if (edition != null)
        {
            if (edition.IsInternal)
                return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

            if (edition.IsFree)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Free subscriptions do not expire and cannot be renewed."
                );

            // Skip billing type validation for free editions
            if (!edition.IsFree)
            {
                var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
                    edition,
                    request.NewType
                );
                if (billingTypeError != null)
                    return billingTypeError;
            }
        }

        // â”€â”€ B2: CREATE NEW ROW instead of in-place overwrite (Stripe pattern) â”€â”€
        // This preserves a complete revenue audit trail per billing cycle.

        // Get the tracked old entity to mark it Expired
        var oldTracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (oldTracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Mark old subscription as Expired (natural lifecycle end)
        oldTracked.Status = SubscriptionStatus.Expired;
        oldTracked.IsActive = false;

        // â”€â”€ RECALCULATE PRICING at current edition rates â”€â”€
        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            request.NewType,
            tenantId,
            ct
        );

        // A1: Check if promotional discount has expired
        var carryPromoDiscount = subscription.PromotionDiscount;
        DateTime? carryPromoExpiresAt = subscription.PromotionExpiresAt;
        Guid? carryPromoId = subscription.AppliedPromotionId;
        string? carryPromoCode = subscription.AppliedPromoCode;
        string? carryPromoName = subscription.AppliedPromotionName;

        if (
            carryPromoDiscount > 0
            && carryPromoExpiresAt.HasValue
            && DateTime.UtcNow > carryPromoExpiresAt.Value
        )
        {
            // Promo has expired â€ do NOT carry forward
            carryPromoDiscount = 0;
            carryPromoExpiresAt = null;
        }

        var totalAmount = pricing.TotalAmount;
        var totalAmountUsd = pricing.TotalAmountUsd;
        if (carryPromoDiscount > 0)
        {
            totalAmount = Math.Max(0, totalAmount - carryPromoDiscount);
            totalAmountUsd = Math.Max(
                0,
                Math.Round(
                    pricing.TotalAmountUsd - (carryPromoDiscount * pricing.ExchangeRateToUsd),
                    2
                )
            );
        }

        // Calculate new end date â€ extend from current EndDate (or now if expired)
        var newEndDate = SubscriptionDateHelper.CalculateRenewalEndDate(
            request.NewType,
            subscription.EndDate
        );

        // Create the new renewal subscription row
        var renewed = new TenantSubscription
        {
            Id = renewedId,
            TenantId = tenantId,
            EditionId = subscription.EditionId,
            Type = request.NewType,
            // C-3 FIX: Paid renewals require payment confirmation before activation
            Status =
                totalAmount > 0 ? SubscriptionStatus.PendingPayment : SubscriptionStatus.Active,
            IsActive = totalAmount <= 0,
            StartDate = DateTime.UtcNow,
            EndDate = newEndDate,
            TrialEndsAt = null, // Renewing always makes it Active
            GracePeriodEndsAt =
                newEndDate.HasValue && edition != null && edition.GracePeriodDays > 0
                    ? newEndDate.Value.AddDays(edition.GracePeriodDays)
                    : null,
            ExpiryBehavior = subscription.ExpiryBehavior,
            Currency = subscription.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = totalAmount,
            TotalAmountUsd = totalAmountUsd,
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
            // Carry forward promotion if still valid
            AppliedPromotionId = carryPromoDiscount > 0 ? carryPromoId : null,
            AppliedPromoCode = carryPromoDiscount > 0 ? carryPromoCode : null,
            AppliedPromotionName = carryPromoDiscount > 0 ? carryPromoName : null,
            PromotionDiscount = carryPromoDiscount,
            PromotionExpiresAt = carryPromoExpiresAt,
            // E1: Fresh concurrency stamp
            ConcurrencyStamp = Guid.NewGuid(),
        };

        await _subscriptionRepo.AddAsync(renewed, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception) when (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var raced = await _subscriptionRepo.GetByIdAsync(renewedId, ct);
            if (raced is not null && !raced.IsDeleted && raced.TenantId == tenantId)
            {
                if (raced.Type != request.NewType)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay();
            }

            throw;
        }

        _featureCache.InvalidateTenant(tenantId);

        return Result.Success();
    }
}
