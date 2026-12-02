using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Billing.CreateBillingPortal;
using Entitlements.Application.DTOs;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.CreateBillingPortal;

/// <summary>
/// Creates a Stripe Billing Portal session for a tenant.
/// Requires the tenant to have an existing GatewayCustomerId (from a previous checkout).
/// </summary>
public sealed class CreateBillingPortalCommandHandler
    : IRequestHandler<CreateBillingPortalCommand, Result<BillingPortalResponse>>
{
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<CreateBillingPortalCommandHandler> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public CreateBillingPortalCommandHandler(
        IPaymentGatewayResolver gatewayResolver,
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        ILogger<CreateBillingPortalCommandHandler> logger,
        ITenantInfoResolver? tenantInfoResolver = null,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _gatewayResolver = gatewayResolver;
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<BillingPortalResponse>> Handle(
        CreateBillingPortalCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantId == null)
            return Result.Failure<BillingPortalResponse>(
                Error.Validation("Billing.InvalidTenantId", "Invalid tenant ID")
            );

        var accessError = await EntitlementsTenantAccessGuard.EnsureCanAccessTenantAsync(
            tenantId.Value,
            _permissionChecker,
            _currentUser,
            ct
        );
        if (accessError is not null)
            return accessError;

        if (
            await InternalProtectionGuard.IsInternalTenantAsync(
                tenantId.Value,
                _tenantInfoResolver,
                ct
            )
        )
            return InternalProtectionGuard.ForbiddenInternalSubscription();

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId.Value, ct);
        if (subscription == null)
        {
            return Result.Failure<BillingPortalResponse>(
                Error.NotFound(
                    "Billing.NoActiveSubscription",
                    "No active subscription found for this tenant."
                )
            );
        }

        if (string.IsNullOrEmpty(subscription.GatewayCustomerId))
        {
            return Result.Failure<BillingPortalResponse>(
                Error.Validation(
                    "Billing.NoGatewayCustomer",
                    "No gateway customer ID found. Complete a checkout session first."
                )
            );
        }

        // Only Stripe supports hosted billing portals
        if (subscription.PaymentGateway != PaymentGatewayType.Stripe)
        {
            return Result.Failure<BillingPortalResponse>(
                Error.Validation(
                    "Billing.PortalNotSupported",
                    $"Billing portal is not supported for {subscription.PaymentGateway}. "
                        + $"Only Stripe subscriptions have a self-service billing portal."
                )
            );
        }

        var gateway = _gatewayResolver.Resolve(subscription.PaymentGateway);
        var result = await gateway.CreatePortalSessionAsync(
            subscription.GatewayCustomerId,
            request.ReturnUrl,
            ct
        );

        _logger.LogInformation(
            "Billing portal session created for Tenant {TenantId}, Customer {CustomerId}, Gateway {Gateway}",
            tenantId.Value,
            subscription.GatewayCustomerId,
            subscription.PaymentGateway
        );

        return Result.Success<BillingPortalResponse>(new BillingPortalResponse(result.Url));
    }
}
