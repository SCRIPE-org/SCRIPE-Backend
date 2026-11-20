using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Application.Settings;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using Entitlements.Application.Constants;
using Entitlements.Application.DTOs;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Application.Commands.Billing.CreateCheckoutSession;

/// <summary>
/// Creates a Stripe Checkout Session for a tenant's PendingPayment subscription.
///
/// Flow:
/// 1. Decrypt tenant/edition IDs
/// 2. Find subscription with PendingPayment (or Active) status
/// 3. Look up edition price for the matching currency + billing cycle
/// 4. Call IPaymentGateway.CreateCheckoutSessionAsync
/// 5. Store returned GatewayCustomerId on the subscription
/// 6. Optionally generate QR code for the checkout URL
/// 7. Optionally send payment link email to tenant admin
/// 8. Return session URL (+ QR + email status) for redirect
/// </summary>
public sealed class CreateCheckoutSessionCommandHandler
    : IRequestHandler<CreateCheckoutSessionCommand, Result<CheckoutSessionResponse>>
{
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IQrCodeService _qrCodeService;
    private readonly IEmailSender _emailSender;
    private readonly BrandingSettings _branding;
    private readonly ILogger<CreateCheckoutSessionCommandHandler> _logger;
    private readonly IEditionRepository? _editionRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public CreateCheckoutSessionCommandHandler(
        IPaymentGatewayResolver gatewayResolver,
        ISubscriptionRepository subscriptionRepo,
        IEditionPriceRepository priceRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IQrCodeService qrCodeService,
        IEmailSender emailSender,
        IOptions<BrandingSettings> branding,
        ILogger<CreateCheckoutSessionCommandHandler> logger,
        IEditionRepository? editionRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _gatewayResolver = gatewayResolver;
        _subscriptionRepo = subscriptionRepo;
        _priceRepo = priceRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _qrCodeService = qrCodeService;
        _emailSender = emailSender;
        _branding = branding.Value;
        _logger = logger;
        _editionRepo = editionRepo;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<CheckoutSessionResponse>> Handle(
        CreateCheckoutSessionCommand request,
        CancellationToken ct
    )
    {
        // ── Step 1: Decrypt IDs ─────────────────────────────────────────────
        var tenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantId == null)
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation("Billing.InvalidTenantId", "Invalid tenant ID")
            );

        var editionId = _idEncryption.TryDecrypt(request.EditionId);
        if (editionId == null)
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation("Billing.InvalidEditionId", "Invalid edition ID")
            );

        if (
            await InternalProtectionGuard.IsInternalTenantAsync(
                tenantId.Value,
                _tenantInfoResolver,
                ct
            )
        )
            return InternalProtectionGuard.ForbiddenInternalSubscription();

        if (_editionRepo is not null)
        {
            var edition = await _editionRepo.GetByIdAsync(editionId.Value, ct);
            if (edition is { IsInternal: true })
                return Error.Forbidden(
                    Core.Application.Localization.ErrorCodes.Forbidden,
                    "Internal company editions cannot be used for checkout sessions."
                );
        }

        // ── Step 2: Find the subscription ───────────────────────────────────
        var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId.Value, ct);
        var subscription = subscriptions
            .Where(s => s.EditionId == editionId.Value && !s.IsDeleted)
            .OrderByDescending(s => s.Status == SubscriptionStatus.PendingPayment ? 1 : 0)
            .ThenByDescending(s => s.CreatedAt)
            .FirstOrDefault();

        if (subscription == null)
        {
            return Result.Failure<CheckoutSessionResponse>(
                Error.NotFound(
                    "Billing.NoPendingSubscription",
                    "No pending subscription found for this edition. Assign an edition first."
                )
            );
        }

        // ── Step 3: Resolve billing cycle and currency ──────────────────────
        if (!Enum.TryParse<SubscriptionType>(request.SubscriptionType, true, out var subType))
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation(
                    "Billing.InvalidSubscriptionType",
                    "SubscriptionType must be Monthly, Yearly, or Lifetime"
                )
            );

        var billingCycle = BillingCycleHelper.ToBillingCycle(subType);
        var currency = Enum.TryParse<Currency>(
            request.Currency ?? "USD",
            true,
            out var parsedCurrency
        )
            ? parsedCurrency
            : Currency.USD;

        // ── Step 4: Determine checkout amount ────────────────────────────────
        // Use the subscription's TotalAmount (already includes promo discount)
        // when available. Fall back to raw edition price only if TotalAmount
        // is zero (shouldn't happen for paid editions).
        var currencyCode = currency.ToString();
        decimal checkoutAmount;

        if (subscription.TotalAmount > 0)
        {
            // TotalAmount is computed at assignment/change time and already
            // factors in any EditionPromotion discount → this is the correct
            // amount to charge the tenant.
            checkoutAmount = subscription.TotalAmount;
        }
        else
        {
            // Fallback: look up the raw edition price (no promo applied)
            var editionPrice = await _priceRepo.GetAsync(
                editionId.Value,
                currency,
                billingCycle,
                ct
            );
            if (editionPrice == null)
            {
                return Result.Failure<CheckoutSessionResponse>(
                    Error.NotFound(
                        "Billing.EditionPriceNotFound",
                        $"No pricing configured for edition {editionId.Value} / {currency} / {billingCycle}"
                    )
                );
            }
            checkoutAmount = editionPrice.Amount;
        }

        // ── Step 5: Convert to smallest currency unit ───────────────────────
        var amountInSmallestUnit = CurrencyHelper.ToSmallestUnit(checkoutAmount, currencyCode);

        var billingInterval = billingCycle switch
        {
            BillingCycle.Monthly => "month",
            BillingCycle.Yearly => "year",
            BillingCycle.Lifetime => "lifetime",
            _ => "month",
        };

        // ── Step 6: Build checkout request ──────────────────────────────────
        // Resolve EditionPrice ID for GatewayPriceMapping cache (PayPal plan reuse)
        Guid editionPriceId = Guid.Empty;
        try
        {
            var priceForCache = await _priceRepo.GetAsync(
                editionId.Value,
                currency,
                billingCycle,
                ct
            );
            editionPriceId = priceForCache?.Id ?? Guid.Empty;
        }
        catch
        {
            // Non-critical — cache lookup fallback will just skip caching for this checkout
        }

        var prefix = _branding.MetricsPrefix;
        var metadata = new Dictionary<string, string>
        {
            [StripeMetadataKeys.SubscriptionId(prefix)] = subscription.Id.ToString(),
            [StripeMetadataKeys.TenantId(prefix)] = tenantId.Value.ToString(),
            [StripeMetadataKeys.EditionId(prefix)] = editionId.Value.ToString(),
            [StripeMetadataKeys.BillingCycle(prefix)] = billingCycle.ToString(),
        };

        // Include promotion audit trail in Stripe metadata
        if (subscription.PromotionDiscount > 0)
        {
            metadata[StripeMetadataKeys.OriginalAmount(prefix)] = subscription.BaseAmount.ToString(
                "F2"
            );
            metadata[StripeMetadataKeys.DiscountAmount(prefix)] =
                subscription.PromotionDiscount.ToString("F2");
            if (!string.IsNullOrEmpty(subscription.AppliedPromotionName))
                metadata[StripeMetadataKeys.PromotionName(prefix)] =
                    subscription.AppliedPromotionName;
        }

        var checkoutRequest = new CheckoutRequest
        {
            TenantId = tenantId.Value,
            EditionId = editionId.Value,
            EditionPriceId = editionPriceId,
            SubscriptionId = subscription.Id,
            EditionName = subscription.Edition?.DisplayNameEn ?? "Subscription",
            AmountInSmallestUnit = amountInSmallestUnit,
            Currency = currency.ToString().ToLowerInvariant(),
            BillingInterval = billingInterval,
            CustomerEmail = string.IsNullOrWhiteSpace(request.SendToEmail)
                ? null
                : request.SendToEmail.Trim(),
            CustomerName = request.TenantName ?? string.Empty,
            GatewayCustomerId = subscription.GatewayCustomerId,
            PromotionCode = request.PromoCode,
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            IdempotencyKey = !string.IsNullOrWhiteSpace(request.IdempotencyKey)
                ? request.IdempotencyKey.Trim()
                : $"tenant-checkout-{subscription.Id:N}",
            Metadata = metadata,
        };

        // Priority: explicit override > tenant default (which handles tenant override → global default)
        IPaymentGateway gateway;
        if (request.GatewayOverride.HasValue)
        {
            gateway = _gatewayResolver.Resolve(request.GatewayOverride.Value);
            subscription.PaymentGateway = request.GatewayOverride.Value;
        }
        else
        {
            gateway = await _gatewayResolver.ResolveForTenantAsync(tenantId.Value, ct);
        }

        var previousCheckoutSessionId = subscription.GatewayCheckoutSessionId;
        var result = await gateway.CreateCheckoutSessionAsync(checkoutRequest, ct);

        var isReplay =
            !string.IsNullOrWhiteSpace(request.IdempotencyKey)
            && !string.IsNullOrWhiteSpace(previousCheckoutSessionId)
            && string.Equals(previousCheckoutSessionId, result.SessionId, StringComparison.Ordinal);

        // ── Step 8: Store customer ID and session ID if returned ────────────
        var subscriptionUpdated = false;
        if (
            !string.IsNullOrEmpty(result.GatewayCustomerId)
            && string.IsNullOrEmpty(subscription.GatewayCustomerId)
        )
        {
            subscription.GatewayCustomerId = result.GatewayCustomerId;
            subscriptionUpdated = true;
        }

        if (
            !string.IsNullOrWhiteSpace(result.SessionId)
            && !string.Equals(
                subscription.GatewayCheckoutSessionId,
                result.SessionId,
                StringComparison.Ordinal
            )
        )
        {
            subscription.GatewayCheckoutSessionId = result.SessionId;
            subscriptionUpdated = true;
        }

        if (subscriptionUpdated)
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        _logger.LogInformation(
            "Checkout session created for Tenant {TenantId}, Edition {EditionId}: {SessionId} (Replay: {IsReplay})",
            tenantId.Value,
            editionId.Value,
            result.SessionId,
            isReplay
        );

        // ── Step 9: Generate QR code if requested ───────────────────────────
        string? qrCodeBase64 = null;
        if (request.GenerateQrCode)
        {
            try
            {
                qrCodeBase64 = _qrCodeService.GenerateDataUri(result.Url);
                _logger.LogInformation(
                    "QR code generated for checkout session {SessionId}",
                    result.SessionId
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to generate QR code for session {SessionId}",
                    result.SessionId
                );
                // Non-critical — continue without QR
            }
        }

        // ── Step 10: Send payment link email if requested (skip on replay) ──
        bool emailSent = false;
        if (!isReplay && !string.IsNullOrWhiteSpace(request.SendToEmail))
        {
            try
            {
                var editionName = subscription.Edition?.DisplayNameEn ?? "Subscription";
                var templateData = new Dictionary<string, string>
                {
                    { "TenantName", request.TenantName ?? "Tenant" },
                    { "EditionName", editionName },
                    { "PaymentUrl", result.Url },
                    { "Amount", checkoutAmount.ToString("N2") },
                    { "Currency", currency.ToString() },
                    { "BillingCycle", billingCycle.ToString() },
                };

                // Embed QR code in email if available
                if (!string.IsNullOrEmpty(qrCodeBase64))
                {
                    templateData["QrCodeDataUri"] = qrCodeBase64;
                }

                await _emailSender
                    .ForRole(EmailSenderRole.Billing)
                    .SendTemplatedEmailAsync(
                        request.SendToEmail.Trim(),
                        "PaymentLink",
                        templateData,
                        ct
                    );

                emailSent = true;
                _logger.LogInformation(
                    "Payment link email sent for checkout session {SessionId}",
                    result.SessionId
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to send payment link email for checkout session {SessionId}",
                    result.SessionId
                );
                // Non-critical — continue without email
            }
        }

        var response = new CheckoutSessionResponse(
            result.SessionId,
            result.Url,
            qrCodeBase64,
            emailSent,
            result.ExpiresAt
        );
        return isReplay ? Result.Replay(response) : Result.Success(response);
    }
}
