using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing;

/// <summary>
/// Creates a Stripe Checkout Session for a tenant's PendingPayment subscription.
///
/// Flow:
/// 1. Decrypt tenant/edition IDs
/// 2. Find subscription with PendingPayment (or Active) status
/// 3. Look up edition price for the matching currency + billing cycle
/// 4. Call IPaymentGateway.CreateCheckoutSessionAsync
/// 5. Store returned StripeCustomerId on the subscription
/// 6. Return session URL for redirect
/// </summary>
public sealed class CreateCheckoutSessionCommandHandler
    : ICommandHandler<CreateCheckoutSessionCommand, CheckoutSessionResponse>
{
    private readonly IPaymentGateway _paymentGateway;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<CreateCheckoutSessionCommandHandler> _logger;

    public CreateCheckoutSessionCommandHandler(
        IPaymentGateway paymentGateway,
        ISubscriptionRepository subscriptionRepo,
        IEditionPriceRepository priceRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<CreateCheckoutSessionCommandHandler> logger)
    {
        _paymentGateway = paymentGateway;
        _subscriptionRepo = subscriptionRepo;
        _priceRepo = priceRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<Result<CheckoutSessionResponse>> Handle(
        CreateCheckoutSessionCommand request,
        CancellationToken ct)
    {
        // ── Step 1: Decrypt IDs ─────────────────────────────────────────────
        var tenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantId == null)
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation("Billing.InvalidTenantId", "Invalid tenant ID"));

        var editionId = _idEncryption.TryDecrypt(request.EditionId);
        if (editionId == null)
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation("Billing.InvalidEditionId", "Invalid edition ID"));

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
                Error.NotFound("Billing.NoPendingSubscription",
                    "No pending subscription found for this edition. Assign an edition first."));
        }

        // ── Step 3: Resolve billing cycle and currency ──────────────────────
        if (!Enum.TryParse<SubscriptionType>(request.SubscriptionType, true, out var subType))
            return Result.Failure<CheckoutSessionResponse>(
                Error.Validation("Billing.InvalidSubscriptionType",
                    "SubscriptionType must be Monthly, Yearly, or Lifetime"));

        var billingCycle = BillingCycleHelper.ToBillingCycle(subType);
        var currency = Enum.TryParse<Currency>(request.Currency ?? "USD", true, out var parsedCurrency)
            ? parsedCurrency
            : Currency.USD;

        // ── Step 4: Look up edition price ───────────────────────────────────
        var editionPrice = await _priceRepo.GetAsync(editionId.Value, currency, billingCycle, ct);
        if (editionPrice == null)
        {
            return Result.Failure<CheckoutSessionResponse>(
                Error.NotFound("Billing.EditionPriceNotFound",
                    $"No pricing configured for edition {editionId.Value} / {currency} / {billingCycle}"));
        }

        // ── Step 5: Convert to smallest currency unit ───────────────────────
        var amountInSmallestUnit = (long)(editionPrice.Amount * 100);

        var billingInterval = billingCycle switch
        {
            BillingCycle.Monthly => "month",
            BillingCycle.Yearly => "year",
            _ => "month"
        };

        // ── Step 6: Build checkout request ──────────────────────────────────
        var checkoutRequest = new CheckoutRequest
        {
            TenantId = tenantId.Value,
            EditionId = editionId.Value,
            SubscriptionId = subscription.Id,
            EditionName = subscription.Edition?.DisplayNameEn ?? "Subscription",
            AmountInSmallestUnit = amountInSmallestUnit,
            Currency = currency.ToString().ToLowerInvariant(),
            BillingInterval = billingInterval,
            CustomerEmail = string.Empty,
            CustomerName = string.Empty,
            GatewayCustomerId = subscription.StripeCustomerId,
            PromotionCode = request.PromoCode,
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            Metadata = new Dictionary<string, string>
            {
                ["nexora_subscription_id"] = subscription.Id.ToString(),
                ["nexora_tenant_id"] = tenantId.Value.ToString(),
                ["nexora_edition_id"] = editionId.Value.ToString(),
                ["nexora_billing_cycle"] = billingCycle.ToString()
            }
        };

        // ── Step 7: Call payment gateway ────────────────────────────────────
        var result = await _paymentGateway.CreateCheckoutSessionAsync(checkoutRequest, ct);

        // ── Step 8: Store customer ID if returned ───────────────────────────
        if (!string.IsNullOrEmpty(result.GatewayCustomerId)
            && string.IsNullOrEmpty(subscription.StripeCustomerId))
        {
            subscription.StripeCustomerId = result.GatewayCustomerId;
            await _unitOfWork.SaveChangesAsync(ct);
        }

        _logger.LogInformation(
            "Checkout session created for Tenant {TenantId}, Edition {EditionId}: {SessionId}",
            tenantId.Value, editionId.Value, result.SessionId);

        return Result.Success<CheckoutSessionResponse>(
            new CheckoutSessionResponse(result.SessionId, result.Url));
    }
}
