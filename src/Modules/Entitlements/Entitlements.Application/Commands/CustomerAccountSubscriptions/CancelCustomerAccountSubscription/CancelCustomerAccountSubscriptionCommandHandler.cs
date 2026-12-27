using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;

/// <summary>
/// Executes the business operations for processing the <see cref="CancelCustomerAccountSubscription"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CancelCustomerAccountSubscriptionCommandHandler
    : IRequestHandler<CancelCustomerAccountSubscriptionCommand, Result>
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public CancelCustomerAccountSubscriptionCommandHandler(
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

    public async Task<Result> Handle(CancelCustomerAccountSubscriptionCommand request, CancellationToken ct)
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

        // Only Active, Trial, Free, and PastDue subscriptions can be cancelled.
        // Cancelled or Expired subscriptions are terminal states.
        if (sub.Status == CustomerAccountSubscriptionStatus.Cancelled)
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["subscription.alreadyCanceled"]);

        if (sub.Status == CustomerAccountSubscriptionStatus.Expired)
            return Error.Validation(ErrorCodes.ValidationFailed, _l["subscription.expired"]);

        var planName = sub.TenantPlan?.Name
            ?? (await _plans.GetByIdAsync(sub.TenantPlanId, ct))?.Name
            ?? "Unknown Plan";

        sub.Status = CustomerAccountSubscriptionStatus.Cancelled;
        sub.CancelledAt = DateTime.UtcNow;
        sub.IsAutoRenew = false;
        sub.ModifiedAt = DateTime.UtcNow;

        _subs.Update(sub);
        await _uow.SaveChangesAsync(ct);

        await _publisher.Publish(
            new DomainEventNotification<CustomerAccountSubscriptionCancelledEvent>(
                new CustomerAccountSubscriptionCancelledEvent(
                    SubscriptionId: id,
                    CustomerAccountId: sub.CustomerAccountId,
                    TenantId: tenantId,
                    PlanName: planName
                )
            ),
            ct
        );

        return Result.Success();
    }
}
