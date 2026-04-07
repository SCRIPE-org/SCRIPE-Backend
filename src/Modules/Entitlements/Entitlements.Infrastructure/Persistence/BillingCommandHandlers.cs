using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence;

// ═══════════════════════════════════════════════════════════════
// Tenant Plan Command Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class CreateTenantPlanCommandHandler
    : ICommandHandler<CreateTenantPlanCommand, string>
{
    private readonly EntitlementsDbContext _db;
    private readonly ILogger<CreateTenantPlanCommandHandler> _logger;

    public CreateTenantPlanCommandHandler(
        EntitlementsDbContext db,
        ILogger<CreateTenantPlanCommandHandler> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        CreateTenantPlanCommand request, CancellationToken ct)
    {
        var tenantId = Guid.Parse(request.TenantId);

        // Parse enums
        if (!Enum.TryParse<Currency>(request.Currency ?? "USD", true, out var currency))
            currency = Currency.USD;

        if (!Enum.TryParse<BillingCycle>(request.BillingCycle ?? "Monthly", true, out var cycle))
            cycle = BillingCycle.Monthly;

        if (!Enum.TryParse<PlanPaymentMode>(request.PaymentMode ?? "Free", true, out var paymentMode))
            paymentMode = PlanPaymentMode.Free;

        // If setting as default, unset any existing default
        if (request.IsDefault)
        {
            var existingDefaults = await _db.TenantPlans
                .Where(p => p.TenantId == tenantId && p.IsDefault)
                .ToListAsync(ct);

            foreach (var existing in existingDefaults)
                existing.IsDefault = false;
        }

        var plan = new TenantPlan
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Currency = currency,
            BillingCycle = cycle,
            PaymentMode = paymentMode,
            TrialDays = request.TrialDays,
            SortOrder = request.SortOrder,
            IsDefault = request.IsDefault,
            IsActive = true,
        };

        // Add features
        if (request.Features?.Count > 0)
        {
            foreach (var f in request.Features)
            {
                plan.Features.Add(new TenantPlanFeature
                {
                    Id = Guid.NewGuid(),
                    TenantPlanId = plan.Id,
                    FeatureKey = f.FeatureKey,
                    Value = f.Value,
                    IsIncluded = f.IsIncluded,
                });
            }
        }

        _db.TenantPlans.Add(plan);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Created tenant plan {PlanName} ({PlanId}) for tenant {TenantId}",
            plan.Name, plan.Id, tenantId);

        return plan.Id.ToString();
    }
}

public sealed class UpdateTenantPlanCommandHandler
    : ICommandHandler<UpdateTenantPlanCommand>
{
    private readonly EntitlementsDbContext _db;

    public UpdateTenantPlanCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(UpdateTenantPlanCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var planId))
            return Error.Validation("Invalid plan ID");

        var plan = await _db.TenantPlans.FindAsync([planId], ct);
        if (plan == null)
            return Error.NotFound("Plan not found");

        plan.Name = request.Name;
        plan.Description = request.Description;

        if (request.Price.HasValue) plan.Price = request.Price.Value;
        if (request.SortOrder.HasValue) plan.SortOrder = request.SortOrder.Value;
        if (request.IsActive.HasValue) plan.IsActive = request.IsActive.Value;

        if (request.Currency != null && Enum.TryParse<Currency>(request.Currency, true, out var currency))
            plan.Currency = currency;

        if (request.BillingCycle != null && Enum.TryParse<BillingCycle>(request.BillingCycle, true, out var cycle))
            plan.BillingCycle = cycle;

        if (request.PaymentMode != null && Enum.TryParse<PlanPaymentMode>(request.PaymentMode, true, out var mode))
            plan.PaymentMode = mode;

        if (request.TrialDays.HasValue) plan.TrialDays = request.TrialDays;

        // Handle default flag
        if (request.IsDefault == true)
        {
            var existingDefaults = await _db.TenantPlans
                .Where(p => p.TenantId == plan.TenantId && p.IsDefault && p.Id != planId)
                .ToListAsync(ct);

            foreach (var existing in existingDefaults)
                existing.IsDefault = false;

            plan.IsDefault = true;
        }
        else if (request.IsDefault == false)
        {
            plan.IsDefault = false;
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DeleteTenantPlanCommandHandler
    : ICommandHandler<DeleteTenantPlanCommand>
{
    private readonly EntitlementsDbContext _db;

    public DeleteTenantPlanCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(DeleteTenantPlanCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var planId))
            return Error.Validation("Invalid plan ID");

        var plan = await _db.TenantPlans
            .Include(p => p.Subscriptions)
            .FirstOrDefaultAsync(p => p.Id == planId, ct);

        if (plan == null)
            return Error.NotFound("Plan not found");

        if (plan.Subscriptions.Any(s => s.Status == SubscriptionStatus.Active))
            return Error.Validation("Cannot delete a plan with active subscriptions");

        _db.TenantPlans.Remove(plan);
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }
}

public sealed class SetPlanFeaturesCommandHandler
    : ICommandHandler<SetPlanFeaturesCommand>
{
    private readonly EntitlementsDbContext _db;

    public SetPlanFeaturesCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(SetPlanFeaturesCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.PlanId, out var planId))
            return Error.Validation("Invalid plan ID");

        var plan = await _db.TenantPlans
            .Include(p => p.Features)
            .FirstOrDefaultAsync(p => p.Id == planId, ct);

        if (plan == null)
            return Error.NotFound("Plan not found");

        // Clear existing features and replace
        _db.Set<TenantPlanFeature>().RemoveRange(plan.Features);

        foreach (var f in request.Features)
        {
            plan.Features.Add(new TenantPlanFeature
            {
                Id = Guid.NewGuid(),
                TenantPlanId = planId,
                FeatureKey = f.FeatureKey,
                Value = f.Value,
                IsIncluded = f.IsIncluded,
            });
        }

        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// User Subscription Command Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class AssignUserToPlanCommandHandler
    : ICommandHandler<AssignUserToPlanCommand, string>
{
    private readonly EntitlementsDbContext _db;
    private readonly IMediator _mediator;
    private readonly ILogger<AssignUserToPlanCommandHandler> _logger;

    public AssignUserToPlanCommandHandler(
        EntitlementsDbContext db, IMediator mediator,
        ILogger<AssignUserToPlanCommandHandler> logger)
    {
        _db = db;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        AssignUserToPlanCommand request, CancellationToken ct)
    {
        var tenantId = Guid.Parse(request.TenantId);
        var userId = Guid.Parse(request.UserId);
        var planId = Guid.Parse(request.TenantPlanId);

        var plan = await _db.TenantPlans.FindAsync([planId], ct);
        if (plan == null)
            return Error.NotFound("Plan not found");

        // Check for existing active subscription
        var existing = await _db.UserSubscriptions
            .FirstOrDefaultAsync(s =>
                s.UserId == userId && s.TenantId == tenantId &&
                s.Status == SubscriptionStatus.Active, ct);

        if (existing != null)
        {
            existing.Status = SubscriptionStatus.Canceled;
        }

        var subscription = new UserSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            TenantPlanId = planId,
            Status = SubscriptionStatus.Active,
            AssignedBy = "Admin",
            StartDate = DateTime.UtcNow,
        };

        // Apply trial if configured
        if (plan.TrialDays.HasValue && plan.TrialDays > 0)
        {
            subscription.Status = SubscriptionStatus.Trialing;
            subscription.TrialEndsAt = DateTime.UtcNow.AddDays(plan.TrialDays.Value);
        }

        _db.UserSubscriptions.Add(subscription);
        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new UserPlanAssignedEvent(
            tenantId, userId, planId, plan.Name, "AdminAssigned"), ct);

        _logger.LogInformation(
            "Assigned user {UserId} to plan {PlanName} in tenant {TenantId}",
            userId, plan.Name, tenantId);

        return subscription.Id.ToString();
    }
}

public sealed class ChangeUserPlanCommandHandler
    : ICommandHandler<ChangeUserPlanCommand>
{
    private readonly EntitlementsDbContext _db;
    private readonly IMediator _mediator;

    public ChangeUserPlanCommandHandler(EntitlementsDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<Result> Handle(ChangeUserPlanCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.SubscriptionId, out var subId))
            return Error.Validation("Invalid subscription ID");

        var sub = await _db.UserSubscriptions
            .Include(s => s.TenantPlan)
            .FirstOrDefaultAsync(s => s.Id == subId, ct);

        if (sub == null)
            return Error.NotFound("Subscription not found");

        var newPlanId = Guid.Parse(request.NewTenantPlanId);
        var newPlan = await _db.TenantPlans.FindAsync([newPlanId], ct);
        if (newPlan == null)
            return Error.NotFound("New plan not found");

        var oldPlan = sub.TenantPlan;
        var isUpgrade = newPlan.Price > oldPlan.Price;

        sub.TenantPlanId = newPlanId;
        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new UserPlanChangedEvent(
            sub.TenantId, sub.UserId, oldPlan.Id, newPlanId,
            oldPlan.Name, newPlan.Name, isUpgrade), ct);

        return Result.Success();
    }
}

public sealed class CancelUserSubscriptionCommandHandler
    : ICommandHandler<CancelUserSubscriptionCommand>
{
    private readonly EntitlementsDbContext _db;
    private readonly IMediator _mediator;

    public CancelUserSubscriptionCommandHandler(EntitlementsDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<Result> Handle(CancelUserSubscriptionCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.SubscriptionId, out var subId))
            return Error.Validation("Invalid subscription ID");

        var sub = await _db.UserSubscriptions
            .Include(s => s.TenantPlan)
            .FirstOrDefaultAsync(s => s.Id == subId, ct);

        if (sub == null)
            return Error.NotFound("Subscription not found");

        sub.Status = SubscriptionStatus.Canceled;
        sub.EndDate = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new UserPlanCanceledEvent(
            sub.TenantId, sub.UserId, sub.TenantPlanId,
            request.Reason ?? "User canceled"), ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// User Plan Override Command Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class SetUserPlanOverrideCommandHandler
    : ICommandHandler<SetUserPlanOverrideCommand, string>
{
    private readonly EntitlementsDbContext _db;

    public SetUserPlanOverrideCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result<string>> Handle(
        SetUserPlanOverrideCommand request, CancellationToken ct)
    {
        var tenantId = Guid.Parse(request.TenantId);
        var userId = Guid.Parse(request.UserId);

        // Upsert: check if override already exists
        var existing = await _db.UserPlanOverrides
            .FirstOrDefaultAsync(o =>
                o.TenantId == tenantId && o.UserId == userId &&
                o.FeatureKey == request.FeatureKey, ct);

        if (existing != null)
        {
            existing.Value = request.Value;
            existing.Reason = request.Reason;
            existing.ExpiresAt = request.ExpiresAt;
        }
        else
        {
            existing = new UserPlanOverride
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = userId,
                FeatureKey = request.FeatureKey,
                Value = request.Value,
                Reason = request.Reason,
                ExpiresAt = request.ExpiresAt,
            };
            _db.UserPlanOverrides.Add(existing);
        }

        await _db.SaveChangesAsync(ct);
        return existing.Id.ToString();
    }
}

public sealed class RemoveUserPlanOverrideCommandHandler
    : ICommandHandler<RemoveUserPlanOverrideCommand>
{
    private readonly EntitlementsDbContext _db;

    public RemoveUserPlanOverrideCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(RemoveUserPlanOverrideCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.OverrideId, out var overrideId))
            return Error.Validation("Invalid override ID");

        var over = await _db.UserPlanOverrides.FindAsync([overrideId], ct);
        if (over == null)
            return Error.NotFound("Override not found");

        _db.UserPlanOverrides.Remove(over);
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// Invoice Command Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class MarkInvoicePaidCommandHandler
    : ICommandHandler<MarkInvoicePaidCommand>
{
    private readonly EntitlementsDbContext _db;
    private readonly IMediator _mediator;

    public MarkInvoicePaidCommandHandler(EntitlementsDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<Result> Handle(MarkInvoicePaidCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.InvoiceId, out var invoiceId))
            return Error.Validation("Invalid invoice ID");

        var invoice = await _db.Invoices.FindAsync([invoiceId], ct);
        if (invoice == null)
            return Error.NotFound("Invoice not found");

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAmount = request.PaidAmount;
        invoice.PaidAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        await _mediator.Publish(new InvoicePaidEvent(
            invoice.TenantId, invoice.Id, invoice.InvoiceNumber), ct);

        return Result.Success();
    }
}

public sealed class VoidInvoiceCommandHandler
    : ICommandHandler<VoidInvoiceCommand>
{
    private readonly EntitlementsDbContext _db;

    public VoidInvoiceCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(VoidInvoiceCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.InvoiceId, out var invoiceId))
            return Error.Validation("Invalid invoice ID");

        var invoice = await _db.Invoices.FindAsync([invoiceId], ct);
        if (invoice == null)
            return Error.NotFound("Invoice not found");

        if (invoice.Status == InvoiceStatus.Paid)
            return Error.Validation("Cannot void a paid invoice");

        invoice.Status = InvoiceStatus.Void;
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// Stripe Connect Command Handlers
// ═══════════════════════════════════════════════════════════════

public sealed class StartStripeOnboardingCommandHandler
    : ICommandHandler<StartStripeOnboardingCommand, string>
{
    private readonly EntitlementsDbContext _db;
    private readonly Core.Application.Abstractions.Payment.IConnectedAccountService _connectService;
    private readonly ILogger<StartStripeOnboardingCommandHandler> _logger;

    public StartStripeOnboardingCommandHandler(
        EntitlementsDbContext db,
        Core.Application.Abstractions.Payment.IConnectedAccountService connectService,
        ILogger<StartStripeOnboardingCommandHandler> logger)
    {
        _db = db;
        _connectService = connectService;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        StartStripeOnboardingCommand request, CancellationToken ct)
    {
        var tenantId = Guid.Parse(request.TenantId);

        var config = await _db.TenantPaymentConfigurations
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, ct);

        if (config == null)
        {
            config = new TenantPaymentConfiguration
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Mode = PaymentCollectionMode.AdminOnly,
            };
            _db.TenantPaymentConfigurations.Add(config);
        }

        // Create or reuse connected account
        if (string.IsNullOrEmpty(config.StripeConnectedAccountId))
        {
            var accountResult = await _connectService.CreateConnectedAccountAsync(
                tenantId,
                request.Email ?? string.Empty,
                request.BusinessName ?? request.BusinessType ?? "company",
                request.Country ?? "US",
                ct);

            config.StripeConnectedAccountId = accountResult.AccountId;
            await _db.SaveChangesAsync(ct);
        }

        // Create onboarding link
        var onboardingResult = await _connectService.CreateOnboardingLinkAsync(
            config.StripeConnectedAccountId,
            $"https://app.nexora.com/settings/payments/return",
            $"https://app.nexora.com/settings/payments/refresh",
            ct);

        _logger.LogInformation(
            "Started Stripe Connect onboarding for tenant {TenantId}", tenantId);

        return onboardingResult.Url;
    }
}

public sealed class UpdatePaymentModeCommandHandler
    : ICommandHandler<UpdatePaymentModeCommand>
{
    private readonly EntitlementsDbContext _db;

    public UpdatePaymentModeCommandHandler(EntitlementsDbContext db) => _db = db;

    public async Task<Result> Handle(UpdatePaymentModeCommand request, CancellationToken ct)
    {
        var tenantId = Guid.Parse(request.TenantId);

        if (!Enum.TryParse<PaymentCollectionMode>(request.PaymentMode, true, out var mode))
            return Error.Validation("Invalid payment mode");

        var config = await _db.TenantPaymentConfigurations
            .FirstOrDefaultAsync(c => c.TenantId == tenantId, ct);

        if (config == null)
        {
            config = new TenantPaymentConfiguration
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
            };
            _db.TenantPaymentConfigurations.Add(config);
        }

        // Cannot enable Stripe Connect mode without a connected account
        if (mode == PaymentCollectionMode.StripeConnect &&
            string.IsNullOrEmpty(config.StripeConnectedAccountId))
        {
            return Error.Validation("Complete Stripe Connect onboarding before enabling this mode");
        }

        config.Mode = mode;
        await _db.SaveChangesAsync(ct);

        return Result.Success();
    }
}
