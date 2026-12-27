using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;

/// <summary>
/// Self-service subscribe handler: end-user subscribes to a tenant plan.
/// Creates a CustomerAccountSubscription in PendingPayment status.
/// The subscription is activated by the Connect webhook handler after Stripe payment succeeds.
///
/// Flow:
///   1. User → POST /self-subscribe { planName, billingCycle }
///   2. This handler creates PendingPayment subscription, returns encrypted ID
///   3. Simulator passes ID as scr_user_sub_id metadata to Stripe Checkout
///   4. Stripe webhook → ProcessConnectWebhookCommandHandler activates it
/// </summary>
public sealed class SelfServiceSubscribeCommandHandler
    : IRequestHandler<SelfServiceSubscribeCommand, Result<string>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly ILogger<SelfServiceSubscribeCommandHandler> _logger;

    public SelfServiceSubscribeCommandHandler(
        ICurrentUser currentUser,
        ICustomerAccountSubscriptionRepository subs,
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer,
        ILogger<SelfServiceSubscribeCommandHandler> logger
    )
    {
        _currentUser = currentUser;
        _subs = subs;
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        SelfServiceSubscribeCommand request,
        CancellationToken ct
    )
    {
        if (!SubscriptionOwner.Matches(_currentUser, request.TenantId, request.CustomerAccountId))
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Invalid subscription owner.");

        // ── Find plan by stable name (not encrypted ID) ──
        var plan = await _plans.GetByNameAndTenantAsync(request.PlanName, request.TenantId, ct);
        if (plan == null || plan.TenantId != request.TenantId || !plan.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // ── Validate billing cycle ──
        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var billingCycle))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]
            );

        var cycleAllowed = billingCycle switch
        {
            PlanBillingCycle.Monthly => plan.AllowMonthly,
            PlanBillingCycle.Yearly => plan.AllowYearly,
            PlanBillingCycle.Lifetime => plan.AllowLifetime,
            PlanBillingCycle.Free => true,
            _ => false,
        };
        if (!cycleAllowed)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]
            );

        // ── Block duplicate active subscriptions ──
        var existing = await _subs.GetActiveForCustomerAccountAsync(
            request.CustomerAccountId,
            request.TenantId,
            ct
        );
        if (existing != null)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l["entities.subscription"] }]
            );

        // ── Also check for existing PendingPayment to avoid double-create ──
        var pendingExisting = await _subs.GetPendingForCustomerAccountAsync(
            request.CustomerAccountId,
            request.TenantId,
            ct
        );
        if (pendingExisting != null)
        {
            if (
                pendingExisting.TenantId != request.TenantId
                || pendingExisting.CustomerAccountId != request.CustomerAccountId
            )
                return Error.Unauthorized(ErrorCodes.Unauthorized, "Invalid subscription owner.");

            // Return the existing pending subscription instead of creating a duplicate
            _logger.LogInformation(
                "Self-subscribe: returning existing PendingPayment subscription {Id} for customer account {CustomerAccountId}",
                pendingExisting.Id,
                request.CustomerAccountId
            );
            return _enc.Encrypt(pendingExisting.Id);
        }

        // ── Enforce MaxUsers cap ──
        var effectiveMax = plan.MaxSubscribers ?? plan.MaxUsers;
        if (effectiveMax > 0)
        {
            var activeCount = await _subs.CountActiveByPlanAsync(plan.Id, ct);
            if (activeCount >= effectiveMax)
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l[
                        "quota.exceeded",
                        new
                        {
                            resource = _l["entities.plan"],
                            current = activeCount,
                            max = effectiveMax,
                        }
                    ]
                );
        }

        var now = DateTime.UtcNow;

        var sub = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = request.CustomerAccountId,
            TenantId = request.TenantId,
            TenantPlanId = plan.Id,
            TenantPlanVersionNumber = plan.CurrentVersion > 0 ? plan.CurrentVersion : null,
            Status = CustomerAccountSubscriptionStatus.PendingPayment,
            StartedAt = now,
            ExpiresAt = null, // Set on activation by webhook
            IsAutoRenew =
                billingCycle != PlanBillingCycle.Lifetime && billingCycle != PlanBillingCycle.Free,
            IsSelfService = true,
            Notes = $"Self-service checkout — {billingCycle}",
            CreatedAt = now,
        };

        await _subs.AddAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "CustomerAccountSubscription {Id} created with PendingPayment status for customer account {CustomerAccountId} on Plan {PlanName} ({BillingCycle})",
            sub.Id,
            request.CustomerAccountId,
            request.PlanName,
            request.BillingCycle
        );

        return _enc.Encrypt(sub.Id);
    }
}
