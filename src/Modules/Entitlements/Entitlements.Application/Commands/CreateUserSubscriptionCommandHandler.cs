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
// CREATE USER SUBSCRIPTION (Assign User to Plan)
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
        //   Free plans â†’ UserSubscriptionStatus.Free (no payment, no expiry)
        //   Plans with trial â†’ Trial â†’ will convert to Active via reconciliation job
        //   All other plans â†’ Active immediately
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
