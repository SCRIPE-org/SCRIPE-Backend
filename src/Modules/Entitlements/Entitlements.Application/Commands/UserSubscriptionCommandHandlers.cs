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

        // Parse the billing cycle from the request
        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var billingCycle))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]);

        // Validate the plan allows this billing cycle
        var cycleAllowed = billingCycle switch
        {
            PlanBillingCycle.Monthly => plan.AllowMonthly,
            PlanBillingCycle.Yearly => plan.AllowYearly,
            PlanBillingCycle.Lifetime => plan.AllowLifetime,
            PlanBillingCycle.Free => true, // Free is always allowed
            _ => false,
        };
        if (!cycleAllowed)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]);

        // Enforce MaxUsers cap (renamed from MaxSubscribers for clarity)
        var effectiveMax = plan.MaxSubscribers ?? plan.MaxUsers;
        if (effectiveMax > 0)
        {
            var activeCount = await _subs.CountActiveByPlanAsync(planId, ct);
            if (activeCount >= effectiveMax)
                return Error.Conflict(ErrorCodes.AlreadyExists,
                    _l["quota.exceeded", new { resource = _l["entities.plan"], current = activeCount, max = effectiveMax }]);
        }

        // Block duplicate active subscriptions for same user+tenant
        var existing = await _subs.GetActiveForUserAsync(userId, tenantId, ct);
        if (existing != null)
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l["entities.subscription"] }]);

        var now = DateTime.UtcNow;
        var hasTrial = plan.AllowTrial && plan.TrialDays > 0;
        var isFree = billingCycle == PlanBillingCycle.Free;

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
            TenantPlanVersionNumber = plan.CurrentVersion > 0 ? plan.CurrentVersion : null,
            Status = initialStatus,
            StartedAt = now,
            TrialEndsAt = hasTrial ? now.AddDays(plan.TrialDays) : null,
            ExpiresAt = billingCycle switch
            {
                PlanBillingCycle.Monthly  => now.AddMonths(1),
                PlanBillingCycle.Yearly   => now.AddYears(1),
                PlanBillingCycle.Lifetime => null,
                PlanBillingCycle.Free     => null,
                _                        => now.AddMonths(1),
            },
            IsAutoRenew = isFree ? false : request.IsAutoRenew,
            IsSelfService = false, // Admin-assigned subscriptions are not self-service
            Notes = request.Notes,
            PromotionCode = request.PromotionCode,
            GracePeriodEndsAt = plan.GracePeriodDays > 0 ? null : null, // Set during expiry reconciliation
            CreatedAt = now,
        };

        // For trial, ExpiresAt should be AFTER the trial ends
        if (hasTrial && sub.ExpiresAt.HasValue)
            sub.ExpiresAt = sub.TrialEndsAt!.Value.AddDays(
                billingCycle == PlanBillingCycle.Yearly ? 365 : 30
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

        var plan = await _plans.GetWithFeaturesAndPricesAsync(sub.TenantPlanId, ct);
        if (plan == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        // Block renewing if the underlying plan has been deactivated
        if (!plan.IsActive)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]);

        // Determine the billing cycle from the plan's pricing matrix.
        // Priority: Monthly > Yearly > Lifetime (most common renewal cycle)
        var renewalCycle = plan.AllowMonthly ? PlanBillingCycle.Monthly
            : plan.AllowYearly ? PlanBillingCycle.Yearly
            : plan.AllowLifetime ? PlanBillingCycle.Lifetime
            : PlanBillingCycle.Monthly;

        // Extend from now or from current ExpiresAt (whichever is later)
        var baseFrom = sub.ExpiresAt.HasValue && sub.ExpiresAt > DateTime.UtcNow
            ? sub.ExpiresAt.Value
            : DateTime.UtcNow;

        sub.ExpiresAt = renewalCycle switch
        {
            PlanBillingCycle.Monthly  => baseFrom.AddMonths(1),
            PlanBillingCycle.Yearly   => baseFrom.AddYears(1),
            PlanBillingCycle.Lifetime => null,
            PlanBillingCycle.Free     => null,
            _                        => baseFrom.AddMonths(1),
        };

        sub.Status = UserSubscriptionStatus.Active;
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

// ──────────────────────────────────────────────────────────────────
// CHANGE USER PLAN (Upgrade / Downgrade)
// ──────────────────────────────────────────────────────────────────

public sealed class ChangeUserPlanCommandHandler
    : ICommandHandler<ChangeUserPlanCommand, string>
{
    private readonly IUserSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;

    public ChangeUserPlanCommandHandler(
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
        ChangeUserPlanCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _enc.Decrypt(request.TenantId);
        var currentSubId = _enc.Decrypt(request.CurrentSubscriptionId);
        var newPlanId = _enc.Decrypt(request.NewTenantPlanId);

        // ── Validate current subscription ──
        var currentSub = await _subs.GetByIdAsync(currentSubId, ct);
        if (currentSub == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (currentSub.TenantId != tenantId)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["errors.forbidden"]);

        // ── Validate new plan ──
        var newPlan = await _plans.GetByIdAsync(newPlanId, ct);
        if (newPlan == null || newPlan.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("plan"));

        if (!newPlan.IsActive)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "plan" }]);

        if (newPlanId == currentSub.TenantPlanId)
            return Error.Validation(ErrorCodes.ValidationFailed,
                "User is already on this plan.");

        // ── Parse billing cycle ──
        if (!Enum.TryParse<PlanBillingCycle>(request.BillingCycle, true, out var billingCycle))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "billingCycle" }]);

        // ── Cancel current subscription ──
        currentSub.Status = UserSubscriptionStatus.Cancelled;
        currentSub.CancelledAt = DateTime.UtcNow;
        currentSub.ModifiedAt = DateTime.UtcNow;
        currentSub.Notes = request.Reason ?? $"Plan changed to {newPlan.Name}";
        _subs.Update(currentSub);

        // ── Create new subscription on the new plan ──
        var newSub = new UserSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = currentSub.UserId,
            TenantPlanId = newPlanId,
            Status = UserSubscriptionStatus.Active,
            StartedAt = DateTime.UtcNow,
            IsAutoRenew = currentSub.IsAutoRenew,
            Notes = $"Plan changed from previous subscription (sub {currentSubId}). Billing: {billingCycle}",
        };

        // Set expiry based on billing cycle
        newSub.ExpiresAt = billingCycle switch
        {
            PlanBillingCycle.Monthly  => DateTime.UtcNow.AddMonths(1),
            PlanBillingCycle.Yearly   => DateTime.UtcNow.AddYears(1),
            PlanBillingCycle.Lifetime => null,
            PlanBillingCycle.Free     => null,
            _                        => DateTime.UtcNow.AddMonths(1),
        };

        // TODO: Version pinning will be added when TenantPlanVersion entity
        // gets a FK on UserSubscription. For now, the user gets the latest
        // active version of the plan at subscription time.

        await _subs.AddAsync(newSub, ct);
        await _uow.SaveChangesAsync(ct);

        var encryptedId = _enc.Encrypt(newSub.Id);

        await _publisher.Publish(
            new DomainEventNotification<UserSubscriptionPlanChangedEvent>(
                new UserSubscriptionPlanChangedEvent(
                    OldSubscriptionId: currentSubId,
                    NewSubscriptionId: newSub.Id,
                    UserId: currentSub.UserId,
                    TenantId: tenantId,
                    OldPlanName: currentSub.TenantPlan?.Name ?? "Unknown",
                    NewPlanName: newPlan.Name,
                    Reason: request.Reason
                )
            ), ct);

        return Result.Success(encryptedId);
    }
}
