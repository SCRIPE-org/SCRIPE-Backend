using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;

/// <summary>
/// Executes the business operations for processing the <see cref="RenewCustomerAccountSubscription"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RenewCustomerAccountSubscriptionCommandHandler
    : IRequestHandler<RenewCustomerAccountSubscriptionCommand, Result>
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public RenewCustomerAccountSubscriptionCommandHandler(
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

    public async Task<Result> Handle(RenewCustomerAccountSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription or tenant ID.");
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var sub = await _subs.GetByIdAsync(id, ct);
        if (sub == null || sub.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Only Active, Trial, and PastDue subscriptions can be renewed.
        // Cancelled → customer must create a new subscription (Cancel + Replace pattern).
        if (sub.Status == CustomerAccountSubscriptionStatus.Cancelled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );

        // Expired → customer must create a new subscription for clean audit trail.
        if (sub.Status == CustomerAccountSubscriptionStatus.Expired)
            return Error.Validation(ErrorCodes.ValidationFailed, _l["subscription.expired"]);

        // Free → never expires, renewing makes no sense. Cancel and assign a paid plan instead.
        if (sub.Status == CustomerAccountSubscriptionStatus.Free)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "subscription" }]
            );

        var plan = await _plans.GetWithFeaturesAndPricesAsync(sub.TenantPlanId, ct);
        if (plan == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block renewing if the underlying plan has been deactivated
        if (!plan.IsActive)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]
            );

        // Determine the billing cycle from the plan's pricing matrix.
        // Priority: Monthly > Yearly > Lifetime (most common renewal cycle)
        var renewalCycle =
            plan.AllowMonthly ? PlanBillingCycle.Monthly
            : plan.AllowYearly ? PlanBillingCycle.Yearly
            : plan.AllowLifetime ? PlanBillingCycle.Lifetime
            : PlanBillingCycle.Monthly;

        // Extend from now or from current ExpiresAt (whichever is later)
        var baseFrom =
            sub.ExpiresAt.HasValue && sub.ExpiresAt > DateTime.UtcNow
                ? sub.ExpiresAt.Value
                : DateTime.UtcNow;

        sub.ExpiresAt = renewalCycle switch
        {
            PlanBillingCycle.Monthly => baseFrom.AddMonths(1),
            PlanBillingCycle.Yearly => baseFrom.AddYears(1),
            PlanBillingCycle.Lifetime => null,
            PlanBillingCycle.Free => null,
            _ => baseFrom.AddMonths(1),
        };

        sub.Status = CustomerAccountSubscriptionStatus.Active;
        sub.ModifiedAt = DateTime.UtcNow;

        _subs.Update(sub);
        await _uow.SaveChangesAsync(ct);

        if (sub.ExpiresAt.HasValue)
        {
            await _publisher.Publish(
                new DomainEventNotification<CustomerAccountSubscriptionRenewedEvent>(
                    new CustomerAccountSubscriptionRenewedEvent(
                        SubscriptionId: id,
                        CustomerAccountId: sub.CustomerAccountId,
                        TenantId: tenantId,
                        PlanName: plan.Name,
                        NewExpiresAt: sub.ExpiresAt.Value,
                        IsAutoRenew: false
                    )
                ),
                ct
            );
        }

        return Result.Success();
    }
}
