using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Constants;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>
/// Phase 2 of the self-service signup saga.
///
/// FREE → delegates to <see cref="AssignEditionCommandHandler"/> directly (bypasses the
/// AstraFlow pipeline so IRequireFeature is skipped — the tenant has no subscription yet).
///
/// TRIAL/CHECKOUT → the webhook-activated path:
///   1. Subscription created with Status=PendingPayment, IsActive=false (NOTHING active yet).
///   2. Stripe Checkout Session: mode=subscription, the pre-synced StripePriceId,
///      allow_promotion_codes=true (promo codes are entered ONLY on Stripe's page — R5),
///      subscription_data.trial_period_days for trials (card collected, $0 first invoice),
///      success_url={FE}/signup/finalize?session_id={CHECKOUT_SESSION_ID}.
///   3. CheckoutSessionId stored on the subscription — the R9 correlation key the webhook
///      matches; the signupRef is NEVER sent to Stripe.
///   4. Gateway failure → compensation: the just-created subscription is soft-deleted and
///      the command fails, so the Host can compensate the Phase-1 tenant (R2).
/// </summary>
public sealed class AssignEditionSelfServiceCommandHandler(
    AssignEditionCommandHandler coreHandler,
    IEditionRepository editionRepo,
    ISubscriptionRepository subscriptionRepo,
    IEditionPriceRepository priceRepo,
    ISubscriptionPricingService pricingService,
    IPaymentGatewayResolver gatewayResolver,
    IIdEncryptionService idEncryption,
    IEntitlementsUnitOfWork unitOfWork,
    IOptions<SignupSettings> signupSettings,
    IOptions<BrandingSettings> branding,
    ILogger<AssignEditionSelfServiceCommandHandler> logger,
    ITenantInfoResolver? tenantInfoResolver = null
) : IRequestHandler<AssignEditionSelfServiceCommand, Result<SelfServiceAssignResult>>
{
    public async Task<Result<SelfServiceAssignResult>> Handle(
        AssignEditionSelfServiceCommand request,
        CancellationToken ct
    )
    {
        var mode = (request.CheckoutMode ?? "free").ToLowerInvariant();

        if (mode == "contact-sales")
            return Error.Validation(
                "contact_sales_required",
                "This edition requires a sales conversation. Use POST /auth/signup/contact-sales."
            );

        var decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = idEncryption.TryDecrypt(request.EditionId);
        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");
        var tenantId = decryptedTenantId.Value;
        var editionId = decryptedEditionId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription();

        var edition = await editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted || edition.IsRetired)
            return Error.NotFound(ErrorCodes.NotFound, "Edition not found.");

        if (edition.IsInternal)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Internal company editions are not available for self-service assignment."
            );

        if (!edition.IsSelfServiceEnabled || edition.IsContactSalesOnly)
            return Error.Validation(
                "not_self_service",
                "This edition is not available for self-service signup."
            );

        // ── FREE: immediate-activation path, strictly limited to free editions ──
        if (mode == "free")
        {
            if (!edition.IsFree)
            {
                return Error.Validation(
                    "payment_required",
                    "This edition requires payment and cannot be assigned for free."
                );
            }

            var internalCommand = new AssignEditionCommand(
                TenantId: request.TenantId,
                EditionId: request.EditionId,
                Type: null, // Auto-resolve from edition
                EndDate: null, // Computed by handler
                ExpiryBehavior: ExpiryBehavior.Fallback,
                Currency: request.Currency,
                PromoCode: null, // Promo codes live on Stripe's page only (R5)
                PromotionId: null,
                SkipPayment: false
            );

            var freeResult = await coreHandler.Handle(internalCommand, ct);
            if (freeResult.IsFailure)
                return freeResult.Error;

            return new SelfServiceAssignResult(
                SubscriptionId: freeResult.Value,
                CheckoutUrl: null,
                CheckoutSessionId: null,
                CheckoutExpiresAt: null
            );
        }

        // ── TRIAL / CHECKOUT: PendingPayment subscription + hosted checkout ──

        var isTrial = mode == "trial" && edition.AllowTrial;

        // Post-trial billing cycle the user picked — also the immediate cycle for paid checkout
        var subType = string.Equals(
            request.BillingCycle,
            "yearly",
            StringComparison.OrdinalIgnoreCase
        )
            ? SubscriptionType.Yearly
            : SubscriptionType.Monthly;

        var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(edition, subType);
        if (billingTypeError != null)
            return billingTypeError;

        var existingBase = await subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (existingBase != null)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Tenant already has an active subscription."
            );

        var billingCycle =
            subType == SubscriptionType.Yearly ? BillingCycle.Yearly : BillingCycle.Monthly;
        var editionPrice = await priceRepo.GetAsync(editionId, request.Currency, billingCycle, ct);
        if (editionPrice == null)
        {
            // Fall back to USD price
            editionPrice = await priceRepo.GetAsync(editionId, Currency.USD, billingCycle, ct);
        }

        if (editionPrice == null)
            return Error.NotFound(
                "price_not_found",
                $"No price configured for this edition (not even USD)."
            );

        var pricing = await pricingService.CalculateAsync(
            editionId,
            request.Currency,
            subType,
            tenantId,
            ct
        );

        // ── 1. PendingPayment subscription — webhook is the only activation truth (R1) ──
        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = editionId,
            Type = subType,
            Status = SubscriptionStatus.PendingPayment,
            IsActive = false,
            StartDate = DateTime.UtcNow,
            EndDate = SubscriptionDateHelper.CalculateEndDate(
                subType,
                null,
                edition.TrialDurationDays
            ),
            ExpiryBehavior = ExpiryBehavior.Fallback,
            Currency = pricing.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = pricing.TotalAmount,
            TotalAmountUsd = pricing.TotalAmountUsd,
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
        };

        await subscriptionRepo.AddAsync(subscription, ct);
        await unitOfWork.SaveChangesAsync(ct);

        // ── 2. Stripe Checkout Session ──
        try
        {
            var fe = signupSettings.Value.FrontendBaseUrl.TrimEnd('/');
            var prefix = branding.Value.MetricsPrefix;

            var checkoutRequest = new CheckoutRequest
            {
                TenantId = tenantId,
                EditionId = editionId,
                EditionPriceId = editionPrice.Id,
                SubscriptionId = subscription.Id,
                EditionName = edition.DisplayNameEn ?? edition.Name,
                AmountInSmallestUnit = CurrencyHelper.ToSmallestUnit(
                    pricing.TotalAmount,
                    pricing.Currency.ToString()
                ),
                Currency = pricing.Currency.ToString().ToLowerInvariant(),
                BillingInterval = subType == SubscriptionType.Yearly ? "year" : "month",
                CustomerEmail = request.CustomerEmail,
                GatewayPriceId =
                    request.Currency == editionPrice.Currency ? editionPrice.StripePriceId : null, // pre-synced catalog Price (§2.2)
                TrialPeriodDays = isTrial ? edition.TrialDurationDays : null,
                AllowPromotionCodes = true, // promo codes ONLY on Stripe's page
                SuccessUrl = $"{fe}/signup/finalize?session_id={{CHECKOUT_SESSION_ID}}",
                CancelUrl = $"{fe}/signup?canceled=1",
                IdempotencyKey = $"self-service-checkout-{subscription.Id:N}",
                Metadata = new Dictionary<string, string>
                {
                    // R9: tenant + subscription correlation only — NEVER the signupRef
                    [StripeMetadataKeys.BillingCycle(prefix)] = billingCycle.ToString(),
                },
            };

            if (string.IsNullOrEmpty(editionPrice.StripePriceId))
            {
                logger.LogWarning(
                    "Self-service checkout for Edition {EditionId} has no synced StripePriceId — "
                        + "falling back to ad-hoc price data. Run the Stripe catalog sync.",
                    editionId
                );
            }

            var currencyStr = pricing.Currency.ToString().ToUpperInvariant();
            var isMena =
                currencyStr is "EGP" or "SAR" or "AED" or "PKR" or "OMR" or "QAR" or "KWD" or "BHD";

            var gatewayType = isMena ? PaymentGatewayType.Paymob : PaymentGatewayType.Stripe;
            var gateway = gatewayResolver.Resolve(gatewayType);
            var session = await gateway.CreateCheckoutSessionAsync(checkoutRequest, ct);

            // ── 3. Store the correlation key (R9) ──
            subscription.GatewayCheckoutSessionId = session.SessionId;
            if (!string.IsNullOrEmpty(session.GatewayCustomerId))
                subscription.GatewayCustomerId = session.GatewayCustomerId;
            await unitOfWork.SaveChangesAsync(ct);

            logger.LogInformation(
                "Self-service checkout created. Tenant: {TenantId}, Subscription: {SubscriptionId}, "
                    + "Session: {SessionId}, Trial: {IsTrial} ({TrialDays}d)",
                tenantId,
                subscription.Id,
                session.SessionId,
                isTrial,
                isTrial ? edition.TrialDurationDays : 0
            );

            return new SelfServiceAssignResult(
                SubscriptionId: idEncryption.Encrypt(subscription.Id),
                CheckoutUrl: session.Url,
                CheckoutSessionId: session.SessionId,
                CheckoutExpiresAt: session.ExpiresAt
            );
        }
        catch (Exception ex)
        {
            // ── 4. Compensation (R2): no checkout ⇒ no pending subscription ──
            logger.LogError(
                ex,
                "Stripe checkout creation failed for Tenant {TenantId} — compensating subscription {SubscriptionId}",
                tenantId,
                subscription.Id
            );

            subscription.IsDeleted = true;
            subscription.DeletedAt = DateTime.UtcNow;
            await unitOfWork.SaveChangesAsync(ct);

            return Error.Problem(
                "checkout_init_failed",
                "Unable to initialize checkout. Please try again in a few moments."
            );
        }
    }
}
