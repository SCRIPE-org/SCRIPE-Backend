using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using MediatR;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// CANCEL USER SUBSCRIPTION
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

public sealed class CancelUserSubscriptionCommandHandler
    : ICommandHandler<CancelUserSubscriptionCommand>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public CancelUserSubscriptionCommandHandler(
        IUserSubscriptionRepository subs,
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

    public async Task<Result> Handle(CancelUserSubscriptionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var sub = await _subs.GetByIdAsync(id, ct);
        if (sub == null || sub.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Only Active, Trial, Free, and PastDue subscriptions can be cancelled.
        // Cancelled or Expired subscriptions are terminal states.
        if (sub.Status == UserSubscriptionStatus.Cancelled)
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["subscription.alreadyCanceled"]);

        if (sub.Status == UserSubscriptionStatus.Expired)
            return Error.Validation(ErrorCodes.ValidationFailed, _l["subscription.expired"]);

        var planName = sub.TenantPlan?.Name
            ?? (await _plans.GetByIdAsync(sub.TenantPlanId, ct))?.Name
            ?? "Unknown Plan";

        sub.Status = UserSubscriptionStatus.Cancelled;
        sub.CancelledAt = DateTime.UtcNow;
        sub.IsAutoRenew = false;
        sub.ModifiedAt = DateTime.UtcNow;

        _subs.Update(sub);
        await _uow.SaveChangesAsync(ct);

        await _publisher.Publish(
            new DomainEventNotification<UserSubscriptionCancelledEvent>(
                new UserSubscriptionCancelledEvent(
                    SubscriptionId: id,
                    UserId: sub.UserId,
                    TenantId: tenantId,
                    PlanName: planName
                )
            ), ct);

        return Result.Success();
    }
}
