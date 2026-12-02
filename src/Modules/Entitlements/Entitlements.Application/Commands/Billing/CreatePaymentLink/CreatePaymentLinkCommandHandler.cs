using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Entitlements.Application.DTOs;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Billing.CreatePaymentLink;

/// <summary>
/// Handler for CreatePaymentLinkCommand — generates a shareable payment link
/// via the configured payment gateway (Stripe / NoOp).
///
/// Flow:
///   1. Validate tenant + edition exist
///   2. Calculate pricing (edition × currency × billing cycle)
///   3. Call IPaymentGateway.CreatePaymentLinkAsync()
///   4. Return the reusable link URL
/// </summary>
public sealed class CreatePaymentLinkCommandHandler
    : IRequestHandler<CreatePaymentLinkCommand, Result<PaymentLinkResponse>>
{
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly IEditionRepository _editionRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public CreatePaymentLinkCommandHandler(
        IPaymentGatewayResolver gatewayResolver,
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ITenantInfoResolver? tenantInfoResolver = null,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _gatewayResolver = gatewayResolver;
        _editionRepo = editionRepo;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _idEncryption = idEncryption;
        _l = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<PaymentLinkResponse>> Handle(
        CreatePaymentLinkCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");

        var tenantId = decryptedTenantId.Value;
        var editionId = decryptedEditionId.Value;

        var accessError = await EntitlementsTenantAccessGuard.EnsureCanAccessTenantAsync(
            tenantId,
            _permissionChecker,
            _currentUser,
            ct
        );
        if (accessError is not null)
            return accessError;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        // ── Validate edition ──
        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        if (edition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot create a payment link for a retired edition."
            );

        // ── Parse subscription type ──
        if (!Enum.TryParse<SubscriptionType>(request.SubscriptionType, true, out var subType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Invalid subscription type: {request.SubscriptionType}"
            );

        if (subType == SubscriptionType.Trial)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Payment links are not applicable for trial subscriptions."
            );

        if (subType == SubscriptionType.Free)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Free subscriptions do not require payment or payment links."
            );

        // ── Parse currency ──
        var currency = Currency.USD; // Default
        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            if (!Enum.TryParse<Currency>(request.Currency, true, out currency))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Invalid currency: {request.Currency}"
                );
        }

        // ── Calculate pricing ──
        var pricing = await _pricingService.CalculateAsync(
            editionId,
            currency,
            subType,
            tenantId,
            ct
        );

        if (pricing.TotalAmount <= 0)
            return Error.Validation(
                "NO_PRICING",
                "No pricing configured for this edition/currency/billing cycle."
            );

        // ── Map billing interval ──
        var billingInterval = subType switch
        {
            SubscriptionType.Monthly => "month",
            SubscriptionType.Yearly => "year",
            SubscriptionType.Lifetime => "one_time",
            SubscriptionType.Free => "one_time",
            _ => "month",
        };

        // ── L-06: Resolve real subscription ID (not a placeholder) ──
        // Look up existing PendingPayment subscription for this tenant+edition,
        // or use the active subscription if the tenant is generating a payment link
        // for a renewal / upgrade path.
        var existingSub = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        var subscriptionId = existingSub?.Id ?? Guid.NewGuid();

        // ── Create the payment link via gateway ──
        var isOneTime = subType == SubscriptionType.Lifetime;
        var linkRequest = new PaymentLinkRequest
        {
            SubscriptionId = subscriptionId,
            EditionName = edition.DisplayNameEn ?? edition.Name,
            AmountInSmallestUnit = CurrencyHelper.ToSmallestUnit(
                pricing.TotalAmount,
                pricing.Currency.ToString()
            ),
            Currency = pricing.Currency.ToString().ToLowerInvariant(),
            BillingInterval = billingInterval,
            IsOneTime = isOneTime,
            Metadata = new Dictionary<string, string>
            {
                ["tenantId"] = tenantId.ToString(),
                ["editionId"] = editionId.ToString(),
                ["subscriptionType"] = subType.ToString(),
                ["subscriptionId"] = subscriptionId.ToString(),
            },
        };

        var gateway = await _gatewayResolver.ResolveForTenantAsync(tenantId, ct);
        var result = await gateway.CreatePaymentLinkAsync(linkRequest, ct);

        return new PaymentLinkResponse(result.Url, result.LinkId);
    }
}
