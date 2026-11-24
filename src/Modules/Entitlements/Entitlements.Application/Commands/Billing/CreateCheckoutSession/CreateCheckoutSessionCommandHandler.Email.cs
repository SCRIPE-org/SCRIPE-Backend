using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Entitlements.Application.Constants;
using Entitlements.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.CreateCheckoutSession;

public sealed partial class CreateCheckoutSessionCommandHandler
{
    private async Task<Guid> TryResolveEditionPriceIdForCacheAsync(
        Guid editionId,
        Currency currency,
        BillingCycle billingCycle,
        CancellationToken ct
    )
    {
        try
        {
            var priceForCache = await _priceRepo.GetAsync(editionId, currency, billingCycle, ct);
            return priceForCache?.Id ?? Guid.Empty;
        }
        catch
        {
            return Guid.Empty;
        }
    }

    private static bool ApplyGatewayCheckoutIdentifiers(
        TenantSubscription subscription,
        string? gatewayCustomerId,
        string? sessionId
    )
    {
        var updated = false;
        if (
            !string.IsNullOrEmpty(gatewayCustomerId)
            && string.IsNullOrEmpty(subscription.GatewayCustomerId)
        )
        {
            subscription.GatewayCustomerId = gatewayCustomerId;
            updated = true;
        }

        if (
            !string.IsNullOrWhiteSpace(sessionId)
            && !string.Equals(
                subscription.GatewayCheckoutSessionId,
                sessionId,
                StringComparison.Ordinal
            )
        )
        {
            subscription.GatewayCheckoutSessionId = sessionId;
            updated = true;
        }

        return updated;
    }

    private CheckoutRequest BuildCheckoutRequest(
        CreateCheckoutSessionCommand request,
        TenantSubscription subscription,
        Guid tenantId,
        Guid editionId,
        Guid editionPriceId,
        long amountInSmallestUnit,
        Currency currency,
        BillingCycle billingCycle,
        string billingInterval
    )
    {
        var prefix = _branding.MetricsPrefix;
        var metadata = new Dictionary<string, string>
        {
            [StripeMetadataKeys.SubscriptionId(prefix)] = subscription.Id.ToString(),
            [StripeMetadataKeys.TenantId(prefix)] = tenantId.ToString(),
            [StripeMetadataKeys.EditionId(prefix)] = editionId.ToString(),
            [StripeMetadataKeys.BillingCycle(prefix)] = billingCycle.ToString(),
        };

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

        return new CheckoutRequest
        {
            TenantId = tenantId,
            EditionId = editionId,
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
    }

    private string? TryGenerateCheckoutQrCode(string checkoutUrl, string sessionId)
    {
        try
        {
            var qrCodeBase64 = _qrCodeService.GenerateDataUri(checkoutUrl);
            _logger.LogInformation(
                "QR code generated for checkout session {SessionId}",
                sessionId
            );
            return qrCodeBase64;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to generate QR code for session {SessionId}",
                sessionId
            );
            return null;
        }
    }

    private async Task<bool> TrySendPaymentLinkEmailAsync(
        CreateCheckoutSessionCommand request,
        TenantSubscription subscription,
        string checkoutUrl,
        string sessionId,
        decimal checkoutAmount,
        Currency currency,
        BillingCycle billingCycle,
        string? qrCodeBase64,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.SendToEmail))
            return false;

        try
        {
            var editionName = subscription.Edition?.DisplayNameEn ?? "Subscription";
            var templateData = new Dictionary<string, string>
            {
                { "TenantName", request.TenantName ?? "Tenant" },
                { "EditionName", editionName },
                { "PaymentUrl", checkoutUrl },
                { "Amount", checkoutAmount.ToString("N2") },
                { "Currency", currency.ToString() },
                { "BillingCycle", billingCycle.ToString() },
            };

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

            _logger.LogInformation(
                "Payment link email sent for checkout session {SessionId}",
                sessionId
            );
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send payment link email for checkout session {SessionId}",
                sessionId
            );
            return false;
        }
    }
}
