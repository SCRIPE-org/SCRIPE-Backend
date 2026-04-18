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

// ──────────────────────────────────────────────────────────────────
// CREATE USER SUBSCRIPTION (Assign User to Plan)
// ──────────────────────────────────────────────────────────────────

public sealed class CreateUserSubscriptionCommandHandler
    : ICommandHandler<CreateUserSubscriptionCommand, string>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public CreateUserSubscriptionCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateUserSubscriptionCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var userId = _enc.Decrypt(request.UserId);
        var planId = _enc.Decrypt(request.TenantPlanId);

        // Verify the plan exists and belongs to this tenant
        var plan = await _plans.GetByIdAsync(planId, ct);
        if (plan == null || plan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        if (!plan.IsActive)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]);

        // Enforce MaxUsers cap
        if (plan.MaxUsers > 0)
        {
            var activeCount = await _subs.CountActiveByPlanAsync(planId, ct);
            if (activeCount >= plan.MaxUsers)
                return Error.Conflict(ErrorCodes.AlreadyExists,
                    _l["quota.exceeded", new { resource = _l["entities.plan"], current = activeCount, max = plan.MaxUsers }]);
        }

        // Block duplicate active subscriptions for same user+tenant
        var existing = await _subs.GetActiveForUserAsync(userId, tenantId, ct);
        if (existing != null)
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l["entities.subscription"] }]);

        var now = DateTime.UtcNow;
        var hasTrial = plan.TrialDays > 0;
        var isFree = plan.BillingCycle == PlanBillingCycle.Free;

        // Determine initial status:
        //   Free plans → UserSubscriptionStatus.Free (no payment, no expiry)
        //   Plans with trial → Trial → will convert to Active via reconciliation job
        //   All other plans → Active immediately
        var initialStatus = isFree
            ? UserSubscriptionStatus.Free
            : hasTrial
                ? UserSubscriptionStatus.Trial
                : UserSubscriptionStatus.Active;

        var sub = new UserSubscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            TenantPlanId = planId,
            Status = initialStatus,
            StartedAt = now,
            TrialEndsAt = hasTrial ? now.AddDays(plan.TrialDays) : null,
            ExpiresAt = plan.BillingCycle switch
            {
                PlanBillingCycle.Monthly  => now.AddMonths(1),
                PlanBillingCycle.Yearly   => now.AddYears(1),
                PlanBillingCycle.Lifetime => null,
                PlanBillingCycle.Free     => null,
                _                         => now.AddMonths(1),
            },
            IsAutoRenew = isFree ? false : request.IsAutoRenew,
            Notes = request.Notes,
            CreatedAt = now,
        };

        // For trial, ExpiresAt should be AFTER the trial ends
        if (hasTrial && sub.ExpiresAt.HasValue)
            sub.ExpiresAt = sub.TrialEndsAt!.Value.AddDays(
                plan.BillingCycle == PlanBillingCycle.Yearly ? 365 : 30
            );

        await _subs.AddAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);

        // Publish domain event after successful persist
        await _publisher.Publish(
            new DomainEventNotification<UserSubscriptionCreatedEvent>(
                new UserSubscriptionCreatedEvent(
                    SubscriptionId: sub.Id,
                    UserId: userId,
                    TenantId: tenantId,
                    TenantPlanId: planId,
                    PlanName: plan.Name,
                    Status: sub.Status
                )
            ), ct);

        return _enc.Encrypt(sub.Id);
    }
}

// ──────────────────────────────────────────────────────────────────
// CANCEL USER SUBSCRIPTION
// ──────────────────────────────────────────────────────────────────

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

// ──────────────────────────────────────────────────────────────────
// RENEW USER SUBSCRIPTION (Manual)
// ──────────────────────────────────────────────────────────────────

public sealed class RenewUserSubscriptionCommandHandler
    : ICommandHandler<RenewUserSubscriptionCommand>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public RenewUserSubscriptionCommandHandler(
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

    public async Task<Result> Handle(RenewUserSubscriptionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var sub = await _subs.GetByIdAsync(id, ct);
        if (sub == null || sub.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Only Active, Trial, and PastDue subscriptions can be renewed.
        // Cancelled → admin must create a new subscription (Cancel + Replace pattern).
        if (sub.Status == UserSubscriptionStatus.Cancelled)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]);

        // Expired → admin must create a new subscription for clean audit trail.
        if (sub.Status == UserSubscriptionStatus.Expired)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["subscription.expired"]);

        // Free → never expires, renewing makes no sense. Cancel and assign a paid plan instead.
        if (sub.Status == UserSubscriptionStatus.Free)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "subscription" }]);

        var plan = await _plans.GetByIdAsync(sub.TenantPlanId, ct);
        if (plan == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block renewing if the underlying plan has been deactivated
        if (!plan.IsActive)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]);

        // Extend from now or from current ExpiresAt (whichever is later)
        var baseFrom = sub.ExpiresAt.HasValue && sub.ExpiresAt > DateTime.UtcNow
            ? sub.ExpiresAt.Value
            : DateTime.UtcNow;

        sub.ExpiresAt = plan.BillingCycle switch
        {
            PlanBillingCycle.Monthly  => baseFrom.AddMonths(1),
            PlanBillingCycle.Yearly   => baseFrom.AddYears(1),
            PlanBillingCycle.Lifetime => null,
            PlanBillingCycle.Free     => null,
            _                         => baseFrom.AddMonths(1),
        };

        sub.Status = plan.BillingCycle == PlanBillingCycle.Free
            ? UserSubscriptionStatus.Free
            : UserSubscriptionStatus.Active;
        sub.ModifiedAt = DateTime.UtcNow;

        _subs.Update(sub);
        await _uow.SaveChangesAsync(ct);

        if (sub.ExpiresAt.HasValue)
        {
            await _publisher.Publish(
                new DomainEventNotification<UserSubscriptionRenewedEvent>(
                    new UserSubscriptionRenewedEvent(
                        SubscriptionId: id,
                        UserId: sub.UserId,
                        TenantId: tenantId,
                        PlanName: plan.Name,
                        NewExpiresAt: sub.ExpiresAt.Value,
                        IsAutoRenew: false
                    )
                ), ct);
        }

        return Result.Success();
    }
}
