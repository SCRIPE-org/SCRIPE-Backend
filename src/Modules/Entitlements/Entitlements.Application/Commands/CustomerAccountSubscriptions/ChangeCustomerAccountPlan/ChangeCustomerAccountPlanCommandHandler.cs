using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;

/// <summary>
/// Executes the business operations for processing the <see cref="ChangeCustomerAccountPlan"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ChangeCustomerAccountPlanCommandHandler
    : IRequestHandler<ChangeCustomerAccountPlanCommand, Result<string>>
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public ChangeCustomerAccountPlanCommandHandler(
        ICustomerAccountSubscriptionRepository subs,
        ITenantPlanRepository plans,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer,
        IPublisher publisher
    )
    {
        _subs = subs;
        _plans = plans;
        _enc = enc;
        _uow = uow;
        _l = localizer;
        _publisher = publisher;
    }

    public async Task<Result<string>> Handle(ChangeCustomerAccountPlanCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        var decryptedCurrentSubId = _enc.TryDecrypt(request.CurrentSubscriptionId);
        var decryptedNewPlanId = _enc.TryDecrypt(request.NewTenantPlanId);
        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedCurrentSubId is null
            || decryptedCurrentSubId == Guid.Empty
            || decryptedNewPlanId is null
            || decryptedNewPlanId == Guid.Empty
        )
            return Error.Validation(
                ErrorCodes.InvalidId,
                "Invalid tenant, subscription, or plan ID."
            );
        var tenantId = decryptedTenantId.Value;
        var currentSubId = decryptedCurrentSubId.Value;
        var newPlanId = decryptedNewPlanId.Value;

        // ── Validate current subscription ──
        var currentSub = await _subs.GetByIdAsync(currentSubId, ct);
        if (currentSub == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (currentSub.TenantId != tenantId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["errors.forbidden"]);

        // Terminal subscriptions stay permanently closed and preserve cancellation history.
        // Returning customers must create a separate new subscription.
        if (currentSub.Status == CustomerAccountSubscriptionStatus.Cancelled)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["subscription.alreadyCanceled"]
            );

        if (currentSub.Status == CustomerAccountSubscriptionStatus.Expired)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["subscription.expired"]);

        // ── Validate new plan ──
        var newPlan = await _plans.GetByIdAsync(newPlanId, ct);
        if (newPlan == null || newPlan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        if (!newPlan.IsActive)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]
            );

        if (newPlanId == currentSub.TenantPlanId)
            return Error.Validation(ErrorCodes.ValidationFailed, "Customer account is already on this plan.");

        // Enforce MaxUsers cap on the destination plan -- mirrors CreateCustomerAccountSubscriptionCommandHandler.
        // Without this, a plan change was the one write path onto a TenantPlan with zero seat
        // enforcement at all (its siblings at least have a count-then-insert check).
        var effectiveMax = newPlan.MaxSubscribers ?? newPlan.MaxUsers;
        if (effectiveMax > 0)
        {
            var activeCount = await _subs.CountActiveByPlanAsync(newPlanId, ct);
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

        // ── Parse billing cycle ──
        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var billingCycle))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]
            );

        // ── Cancel current subscription ──
        currentSub.Status = CustomerAccountSubscriptionStatus.Cancelled;
        currentSub.CancelledAt = DateTime.UtcNow;
        currentSub.ModifiedAt = DateTime.UtcNow;
        currentSub.Notes = request.Reason ?? $"Plan changed to {newPlan.Name}";
        _subs.Update(currentSub);

        // ── Create new subscription on the new plan ──
        var newSub = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerAccountId = currentSub.CustomerAccountId,
            TenantPlanId = newPlanId,
            Status = CustomerAccountSubscriptionStatus.Active,
            StartedAt = DateTime.UtcNow,
            IsAutoRenew = currentSub.IsAutoRenew,
            Notes =
                $"Plan changed from previous subscription (sub {currentSubId}). Billing: {billingCycle}",
            // Set expiry based on billing cycle
            ExpiresAt = billingCycle switch
            {
                PlanBillingCycle.Monthly => DateTime.UtcNow.AddMonths(1),
                PlanBillingCycle.Yearly => DateTime.UtcNow.AddYears(1),
                PlanBillingCycle.Lifetime => null,
                PlanBillingCycle.Free => null,
                _ => DateTime.UtcNow.AddMonths(1),
            },
        };

        // TODO: Version pinning will be added when TenantPlanVersion entity
        // gets a FK on CustomerAccountSubscription. For now, the customer account gets the latest
        // active version of the plan at subscription time.

        await _subs.AddAsync(newSub, ct);
        await _uow.SaveChangesAsync(ct);

        var encryptedId = _enc.Encrypt(newSub.Id);

        await _publisher.Publish(
            new DomainEventNotification<CustomerAccountSubscriptionPlanChangedEvent>(
                new CustomerAccountSubscriptionPlanChangedEvent(
                    OldSubscriptionId: currentSubId,
                    NewSubscriptionId: newSub.Id,
                    CustomerAccountId: currentSub.CustomerAccountId,
                    TenantId: tenantId,
                    OldPlanName: currentSub.TenantPlan?.Name ?? "Unknown",
                    NewPlanName: newPlan.Name,
                    Reason: request.Reason
                )
            ),
            ct
        );

        return Result.Success(encryptedId);
    }
}
