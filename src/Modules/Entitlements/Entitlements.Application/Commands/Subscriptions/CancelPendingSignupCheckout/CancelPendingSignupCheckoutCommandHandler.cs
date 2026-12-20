using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.CancelPendingSignupCheckout;

/// <summary>
/// Request to cancel a PendingPayment signup subscription and expire its Stripe
/// Checkout Session.  Used by the Host when:
///   (a) the user picks a different plan before completing payment (change-plan flow), or
///   (b) Phase-2 compensation needs to undo a partially-created checkout.
///
/// Both fields are optional — pass null when the relevant object was never created.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: Cancels pending checkout subscription and expires Stripe session safely"
)]
public sealed record CancelPendingSignupCheckoutCommand(
    /// <summary>Encrypted TenantSubscription ID. Null → skip subscription cancellation.</summary>
    string? SubscriptionId,
    /// <summary>Stripe checkout session ID (cs_xxx). Null → skip Stripe expiry.</summary>
    string? CheckoutSessionId
) : ICommand;

/// <summary>
/// Cancels a PendingPayment subscription (soft-delete) and expires the Stripe
/// Checkout Session (best-effort). Both operations are independent — a failure
/// on the Stripe call does NOT roll back the subscription cancellation.
/// Stripe sessions auto-expire at their TTL (24 h) as a backstop.
/// </summary>
public sealed class CancelPendingSignupCheckoutCommandHandler
    : IRequestHandler<CancelPendingSignupCheckoutCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILogger<CancelPendingSignupCheckoutCommandHandler> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _rlsElevation;

    public CancelPendingSignupCheckoutCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IPaymentGatewayResolver gatewayResolver,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger<CancelPendingSignupCheckoutCommandHandler> logger,
        ITenantInfoResolver? tenantInfoResolver = null,
        ICurrentUser? currentUser = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _gatewayResolver = gatewayResolver;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
        _currentUser = currentUser;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(
        CancelPendingSignupCheckoutCommand request,
        CancellationToken ct
    )
    {
        // ── 1. Soft-delete the PendingPayment subscription ──
        if (!string.IsNullOrEmpty(request.SubscriptionId))
        {
            var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
            if (subId.HasValue)
            {
                using var rlsScope =
                    _currentUser?.IsAuthenticated == true
                        ? null
                        : _rlsElevation?.Begin(
                            RlsElevationReason.PreAuthLookup,
                            "CancelPendingSignupCheckoutCommandHandler.Handle"
                        );
                var sub = await _subscriptionRepo.GetByIdAsync(subId.Value, ct);
                if (
                    sub != null
                    && await InternalProtectionGuard.IsInternalTenantAsync(
                        sub.TenantId,
                        _tenantInfoResolver,
                        ct
                    )
                )
                {
                    return InternalProtectionGuard.ForbiddenInternalSubscription();
                }

                if (
                    sub != null
                    && sub.Status == SubscriptionStatus.PendingPayment
                    && !sub.IsDeleted
                )
                {
                    sub.IsDeleted = true;
                    sub.DeletedAt = DateTime.UtcNow;
                    await _unitOfWork.SaveChangesAsync(ct);

                    _logger.LogInformation(
                        "CancelPendingSignupCheckout: soft-deleted subscription {SubscriptionId}",
                        subId.Value
                    );
                }
            }
        }

        // ── 2. Expire the Stripe checkout session (best-effort) ──
        if (!string.IsNullOrEmpty(request.CheckoutSessionId))
        {
            try
            {
                var gateway = _gatewayResolver.Resolve(PaymentGatewayType.Stripe);
                await gateway.ExpireCheckoutSessionAsync(request.CheckoutSessionId, ct);

                _logger.LogInformation(
                    "CancelPendingSignupCheckout: expired Stripe session {SessionId}",
                    request.CheckoutSessionId
                );
            }
            catch (Exception ex)
            {
                // Best-effort — Stripe sessions auto-expire at their TTL
                _logger.LogWarning(
                    ex,
                    "CancelPendingSignupCheckout: could not expire Stripe session {SessionId} "
                        + "(it will auto-expire at its TTL)",
                    request.CheckoutSessionId
                );
            }
        }

        return Result.Success();
    }
}
