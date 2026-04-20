using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SHARED HELPERS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

internal static class SubscriptionDateHelper
{
    /// <summary>
    /// Auto-calculate EndDate from SubscriptionType + optional explicit date.
    /// Monthlyâ†’+1mo, Yearlyâ†’+1yr, Trialâ†’+trialDuration (or custom), Lifetimeâ†’null.
    /// </summary>
    public static DateTime? CalculateEndDate(
        SubscriptionType type,
        DateTime? explicitEndDate = null,
        int trialDurationDays = 14
    )
    {
        var now = DateTime.UtcNow;
        return type switch
        {
            SubscriptionType.Monthly => now.AddMonths(1),
            SubscriptionType.Yearly => now.AddYears(1),
            SubscriptionType.Trial => explicitEndDate ?? now.AddDays(trialDurationDays),
            SubscriptionType.Lifetime => null,
            SubscriptionType.AddOn => explicitEndDate,
            _ => explicitEndDate,
        };
    }

    /// <summary>
    /// Calculate renewal EndDate: extend from current EndDate (or now if null/past).
    /// </summary>
    public static DateTime? CalculateRenewalEndDate(
        SubscriptionType newType,
        DateTime? currentEndDate
    )
    {
        if (newType == SubscriptionType.Lifetime)
            return null; // Lifetime = no end

        var baseDate =
            (currentEndDate.HasValue && currentEndDate.Value > DateTime.UtcNow)
                ? currentEndDate.Value
                : DateTime.UtcNow;

        return newType switch
        {
            SubscriptionType.Monthly => baseDate.AddMonths(1),
            SubscriptionType.Yearly => baseDate.AddYears(1),
            _ => baseDate.AddMonths(1),
        };
    }

    /// <summary>Validates that the requested billing type is allowed for this edition.</summary>
    public static Error? ValidateBillingTypeAllowed(Edition edition, SubscriptionType type)
    {
        return type switch
        {
            SubscriptionType.Monthly when !edition.AllowMonthly => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Monthly subscriptions are not available for this edition."
            ),
            SubscriptionType.Yearly when !edition.AllowYearly => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Yearly subscriptions are not available for this edition."
            ),
            SubscriptionType.Lifetime when !edition.AllowLifetime => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Lifetime subscriptions are not available for this edition."
            ),
            SubscriptionType.Trial when !edition.AllowTrial => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Trial subscriptions are not available for this edition."
            ),
            _ => null,
        };
    }

    /// <summary>Calculate pro-rata refund: (remaining days / total days) Ã— TotalAmount.</summary>
    /// <param name="sub">The subscription to calculate refund for.</param>
    /// <param name="originalEndDate">The original end date BEFORE any mutation (e.g. setting EndDate = UtcNow on cancel).</param>
    public static decimal CalculateProRataRefund(
        TenantSubscription sub,
        DateTime? originalEndDate = null
    )
    {
        var endDate = originalEndDate ?? sub.EndDate;
        if (!endDate.HasValue || sub.Type == SubscriptionType.Lifetime)
            return 0;
        var totalDays = (endDate.Value - sub.StartDate).TotalDays;
        if (totalDays <= 0)
            return 0;
        var remainingDays = Math.Max(0, (endDate.Value - DateTime.UtcNow).TotalDays);
        return Math.Round(sub.TotalAmount * (decimal)(remainingDays / totalDays), 2);
    }

    /// <summary>
    /// Resolves the final refund amount based on RefundType, custom amount, and auto-calculated pro-rata.
    /// Must be called BEFORE mutating EndDate on cancel.
    /// </summary>
    /// <param name="sub">The subscription.</param>
    /// <param name="refundType">None, Full, or ProRata.</param>
    /// <param name="customAmount">Optional custom refund amount (overrides pro-rata auto-calc).</param>
    /// <param name="originalEndDate">The subscription's original EndDate before any mutation.</param>
    public static decimal ResolveRefundAmount(
        TenantSubscription sub,
        RefundType refundType,
        decimal? customAmount = null,
        DateTime? originalEndDate = null
    )
    {
        if (refundType == RefundType.None)
            return 0;

        if (refundType == RefundType.Full)
            return sub.TotalAmount;

        if (customAmount.HasValue && customAmount.Value > 0)
        {
            // Do not clamp to TotalAmount. Admins can grant arbitrary custom refunds
            // (e.g. courtesy credits or compensating for other factors) even if
            // TotalAmount is $0.
            return Math.Round(customAmount.Value, 2);
        }

        // G7: Day-0 (within 1-hour) cancellation ” ProRata refund is $0 to prevent abuse
        if (refundType == RefundType.ProRata)
        {
            var activeHours = (DateTime.UtcNow - sub.StartDate).TotalHours;
            if (activeHours < 1.0)
                return 0m; // Subscription active less than 1 hour ” no refund
        }

        return CalculateProRataRefund(sub, originalEndDate);
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// ASSIGN EDITION HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for AssignEditionCommand ” creates a base subscription.</summary>
public sealed class AssignEditionCommandHandler : ICommandHandler<AssignEditionCommand, string>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionConstraintValidator _constraintValidator;
    private readonly ITenantHierarchyService _hierarchyService;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantResourceCountProvider _resourceCountProvider;
    private readonly ITrialSnapshotRepository _snapshotRepo;
    private readonly IQuotaCounterProvisioner _quotaProvisioner;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly ICurrencyExchangeService _currencyExchange;
    private readonly IEmailSender _emailSender;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly ILogger<AssignEditionCommandHandler> _logger;

    public AssignEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ITenantHierarchyService hierarchyService,
        ICurrentUser currentUser,
        ITenantResourceCountProvider resourceCountProvider,
        ITrialSnapshotRepository snapshotRepo,
        IQuotaCounterProvisioner quotaProvisioner,
        ISubscriptionPricingService pricingService,
        IEditionPromotionRepository promoRepo,
        ICurrencyExchangeService currencyExchange,
        IEmailSender emailSender,
        ITenantAdminEmailResolver contactResolver,
        ILogger<AssignEditionCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _constraintValidator = constraintValidator;
        _hierarchyService = hierarchyService;
        _currentUser = currentUser;
        _resourceCountProvider = resourceCountProvider;
        _snapshotRepo = snapshotRepo;
        _quotaProvisioner = quotaProvisioner;
        _pricingService = pricingService;
        _promoRepo = promoRepo;
        _currencyExchange = currencyExchange;
        _emailSender = emailSender;
        _contactResolver = contactResolver;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(AssignEditionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var editionId = _idEncryption.Decrypt(request.EditionId);

        if (tenantId == Guid.Empty || editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");

        // Validate edition exists and is not retired
        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        // â”€â”€ Auto-resolve subscription type from edition if not explicitly set â”€â”€
        // When no type is sent (frontend couldn't determine allowed types), pick the first
        // type the edition permits, in priority order: Trial â†’ Monthly â†’ Yearly â†’ Lifetime
        var resolvedType = request.Type;
        if (resolvedType == default)
        {
            if (edition.AllowTrial)
                resolvedType = SubscriptionType.Trial;
            else if (edition.AllowMonthly)
                resolvedType = SubscriptionType.Monthly;
            else if (edition.AllowYearly)
                resolvedType = SubscriptionType.Yearly;
            else if (edition.AllowLifetime)
                resolvedType = SubscriptionType.Lifetime;
            else
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["subscription.noAllowedTypes"]
                );
        }

        // â”€â”€ Billing Type Validation (per-edition controls) â”€â”€
        var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
            edition,
            resolvedType
        );
        if (billingTypeError != null)
            return billingTypeError;

        // â”€â”€ Trial-once-per-edition validation â”€â”€
        if (resolvedType == SubscriptionType.Trial)
        {
            var history = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            var alreadyTrialed = history.Any(s =>
                s.EditionId == editionId && s.Type == SubscriptionType.Trial
            );
            if (alreadyTrialed)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "This tenant has already used a trial for this edition. Trials are one-time per edition."
                );
        }

        // Child <= Parent Constraint Logic
        var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(tenantId, ct);
        var constraintResult = await _constraintValidator.ValidateEditionAssignmentAsync(
            parentTenantId,
            editionId,
            ct
        );
        if (constraintResult.IsFailure)
            return constraintResult.Error;

        // Check no existing active base subscription
        var existingBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (existingBase != null)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Tenant already has an active subscription. Use the change endpoint instead."
            );

        // â”€â”€ AUTO-CALCULATE EndDate from Type â”€â”€
        var calculatedEndDate = SubscriptionDateHelper.CalculateEndDate(
            resolvedType,
            request.EndDate,
            edition.TrialDurationDays
        );

        // â”€â”€ CALCULATE PRICING â”€â”€
        var pricing = await _pricingService.CalculateAsync(
            editionId,
            request.Currency,
            resolvedType,
            tenantId,
            ct
        );

        // â”€â”€ APPLY PROMOTION (by ID or by PromoCode) â”€â”€
        Guid? appliedPromoId = null;
        string? appliedPromotionName = null;
        decimal promoDiscount = 0;

        EditionPromotion? promo = null;

        // Path 1: PromotionId provided (auto-applied from dropdown)
        if (!string.IsNullOrWhiteSpace(request.PromotionId))
        {
            var promoIdGuid = _idEncryption.Decrypt(request.PromotionId);
            if (promoIdGuid != Guid.Empty)
                promo = await _promoRepo.GetByIdAsync(promoIdGuid, ct);
            if (promo == null || promo.IsDeleted || !promo.IsActive)
                return Error.Validation("INVALID_PROMOTION", "Invalid or inactive promotion.");

            // Validate promo code if the promotion requires one
            if (promo.RequiresCode)
            {
                // When admin selected promotion by ID, auto-resolve code from entity.
                // Only require manual code entry when no PromotionId was given (Path 2).
                var effectiveCode = !string.IsNullOrWhiteSpace(request.PromoCode)
                    ? request.PromoCode
                    : promo.PromoCode; // Auto-resolve from entity

                if (string.IsNullOrWhiteSpace(effectiveCode))
                    return Error.Validation(
                        "PROMO_CODE_REQUIRED",
                        "This promotion requires a promo code."
                    );
                if (
                    !string.Equals(
                        promo.PromoCode,
                        effectiveCode.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    return Error.Validation(
                        "INVALID_PROMO_CODE",
                        "The promo code entered is incorrect."
                    );
            }
        }
        // Path 2: PromoCode provided (manual entry)
        else if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            promo = await _promoRepo.GetByPromoCodeAsync(editionId, request.PromoCode, ct);
            if (promo == null)
                return Error.Validation("INVALID_PROMO_CODE", "Invalid or expired promo code.");
        }

        if (promo != null)
        {
            // Validate promotion constraints
            var now = DateTime.UtcNow;
            if (promo.ValidFrom.HasValue && now < promo.ValidFrom.Value)
                return Error.Validation("PROMO_NOT_STARTED", "This promotion has not started yet.");
            if (promo.ValidUntil.HasValue && now > promo.ValidUntil.Value)
                return Error.Validation("PROMO_EXPIRED", "This promotion has expired.");
            if (
                promo.MaxRedemptions.HasValue
                && promo.CurrentRedemptions >= promo.MaxRedemptions.Value
            )
                return Error.Validation(
                    "PROMO_LIMIT_REACHED",
                    "Promotion redemption limit reached."
                );
            if (promo.ApplicableCycle.HasValue)
            {
                var subBillingCycle = resolvedType switch
                {
                    SubscriptionType.Monthly => BillingCycle.Monthly,
                    SubscriptionType.Yearly => BillingCycle.Yearly,
                    SubscriptionType.Lifetime => BillingCycle.Lifetime,
                    _ => (BillingCycle?)null,
                };
                if (subBillingCycle != promo.ApplicableCycle.Value)
                    return Error.Validation(
                        "PROMO_CYCLE_MISMATCH",
                        $"This promotion only applies to {promo.ApplicableCycle} subscriptions."
                    );
            }

            // FirstTimeOnly check
            if (promo.FirstTimeOnly)
            {
                var history = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
                var hasPriorSub = history.Any(s => s.EditionId == editionId);
                if (hasPriorSub)
                    return Error.Validation(
                        "PROMO_FIRST_TIME_ONLY",
                        "This promotion is only available for first-time subscribers to this edition."
                    );
            }

            // Per-tenant duplicate check
            {
                var history = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
                var alreadyUsed = history.Any(s => s.AppliedPromotionId == promo.Id);
                if (alreadyUsed)
                    return Error.Validation(
                        "PROMO_ALREADY_USED",
                        "This promotion has already been used on this tenant."
                    );
            }

            // Calculate discount
            if (promo.Type == PromotionType.Percentage)
            {
                promoDiscount = pricing.TotalAmount * (promo.DiscountValue / 100m);
            }
            else // FixedAmount ” convert from promo currency to subscription currency
            {
                var promoAmount = promo.DiscountValue;
                if (
                    promo.DiscountCurrency.HasValue
                    && promo.DiscountCurrency.Value != pricing.Currency
                )
                {
                    promoAmount = await _currencyExchange.ConvertAsync(
                        promo.DiscountValue,
                        promo.DiscountCurrency.Value,
                        pricing.Currency
                    );
                }
                promoDiscount = Math.Min(promoAmount, pricing.TotalAmount);
            }

            promoDiscount = Math.Round(promoDiscount, 2);
            appliedPromoId = promo.Id;
            appliedPromotionName = promo.Name;

            // Increment redemption counter
            promo.CurrentRedemptions++;
        }

        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = editionId,
            Type = resolvedType,
            // â”€â”€ GAP-03: Payment-gated subscription status â”€â”€
            // Trial â†’ Trialing (no payment needed)
            // Paid + SkipPayment â†’ Active (admin override for demos/manual billing)
            // Paid + pricing > 0 â†’ PendingPayment (requires checkout completion)
            // Paid + pricing = 0 (free edition) â†’ Active
            Status =
                resolvedType == SubscriptionType.Trial ? SubscriptionStatus.Trialing
                : (pricing.TotalAmount > 0 && !request.SkipPayment)
                    ? SubscriptionStatus.PendingPayment
                : SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            EndDate = calculatedEndDate,
            TrialEndsAt = resolvedType == SubscriptionType.Trial ? calculatedEndDate : null,
            GracePeriodEndsAt =
                calculatedEndDate.HasValue && edition.GracePeriodDays > 0
                    ? calculatedEndDate.Value.AddDays(edition.GracePeriodDays)
                    : null,
            // C-2 FIX: Only immediately active for Active/Trialing ” PendingPayment must wait for webhook
            IsActive =
                (resolvedType == SubscriptionType.Trial)
                || (pricing.TotalAmount <= 0)
                || request.SkipPayment,
            ExpiryBehavior = request.ExpiryBehavior,
            // â”€â”€ Pricing fields â”€â”€
            Currency = pricing.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = pricing.TotalAmount - promoDiscount,
            TotalAmountUsd = pricing.TotalAmountUsd - (promoDiscount * pricing.ExchangeRateToUsd),
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
            // â”€â”€ Promotion tracking â”€â”€
            AppliedPromotionId = appliedPromoId,
            AppliedPromoCode = promo?.PromoCode,
            AppliedPromotionName = appliedPromotionName,
            PromotionDiscount = promoDiscount,
            // A1: Track when promo expires (based on DurationDays)
            PromotionExpiresAt =
                promo != null && promo.DurationDays > 0
                    ? DateTime.UtcNow.AddDays(promo.DurationDays)
                    : null,
        };

        await _subscriptionRepo.AddAsync(subscription, ct);

        // Capture trial snapshot for overflow detection on trial expiry
        if (resolvedType == SubscriptionType.Trial)
        {
            var snapshot = new TrialSnapshot
            {
                Id = Guid.NewGuid(),
                SubscriptionId = subscription.Id,
                TenantId = tenantId,
                AdminCount = await _resourceCountProvider.GetAdminCountAsync(tenantId, ct),
                RoleCount = await _resourceCountProvider.GetRoleCountAsync(tenantId, ct),
                SubTenantCount = await _resourceCountProvider.GetSubTenantCountAsync(tenantId, ct),
                UserGroupCount = await _resourceCountProvider.GetUserGroupCountAsync(tenantId, ct),
                CapturedAt = DateTime.UtcNow,
            };
            await _snapshotRepo.AddAsync(snapshot, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for this tenant
        _featureCache.InvalidateTenant(tenantId);

        // â”€â”€ GAP-A Fix: Only sync permissions for ACTIVE / TRIALING subscriptions â”€â”€
        // PendingPayment subscriptions must NOT trigger permission granting.
        // Permissions will be granted later via webhook when payment is confirmed.
        if (subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing)
        {
            // Auto-populate tenant permissions based on edition
            var effectiveFeatures = await GetEffectiveFeaturesAsync(edition, ct);

            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: tenantId,
                        EditionId: editionId,
                        EditionName: edition.Name,
                        EndDate: calculatedEndDate,
                        EffectiveFeatures: effectiveFeatures,
                        SubscriptionStatus: subscription.Status.ToString(),
                        AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                        BundleExpansions: null
                    )
                ),
                ct
            );

            // Provision QuotaCounter rows based on edition features and AdminPoolMode
            await _quotaProvisioner.ProvisionAsync(tenantId, effectiveFeatures, parentTenantId, ct);
        }
        else
        {
            // PendingPayment ” permissions will be granted after webhook confirms payment
        }

        // ── IMMEDIATE TRIAL ACTIVATION EMAIL ──
        // Send a rich "Trial Activated" email to the tenant's protected admin immediately,
        // so they don't wait up to 17 hours for the TrialNotificationJob background job.
        if (subscription.Type == SubscriptionType.Trial)
        {
            // Fire-and-forget: email failure must NOT block the subscription flow
            _ = SendTrialActivationEmailAsync(tenantId, edition, subscription);
        }

        return _idEncryption.Encrypt(subscription.Id);
    }

    // Note: QuotaCounterProvisioner is called from ChangeEditionCommandHandler's shared path

    private async Task<Dictionary<string, string>> GetEffectiveFeaturesAsync(
        Edition edition,
        CancellationToken ct = default
    )
    {
        var editionWithFeatures = await _editionRepo.GetWithFeaturesAsync(edition.Id, ct);
        var editionFeatures = editionWithFeatures?.Features ?? new List<EditionFeature>();

        var effective = new Dictionary<string, string>();
        foreach (var ef in editionFeatures)
        {
            if (!string.IsNullOrEmpty(ef.Feature?.Name))
            {
                effective[ef.Feature.Name] = ef.Value;
            }
        }

        return effective;
    }

    /// <summary>
    /// Fire-and-forget: sends a trial activation email to the tenant's protected admin.
    /// </summary>
    private async Task SendTrialActivationEmailAsync(
        Guid tenantId,
        Edition edition,
        TenantSubscription subscription
    )
    {
        try
        {
            var contact = await _contactResolver.ResolveAsync(tenantId);
            if (contact == null)
                return;

            var editionName = edition.DisplayNameEn ?? edition.Name;
            var trialEndDate = subscription.TrialEndsAt ?? subscription.EndDate;
            var daysRemaining = trialEndDate.HasValue
                ? (int)(trialEndDate.Value - DateTime.UtcNow).TotalDays
                : 14;

            var subject = $"Your {daysRemaining}-Day Free Trial of {editionName} Has Started!";
            var body = BuildTrialActivationEmail(
                contact.DisplayName,
                contact.TenantName,
                editionName,
                daysRemaining,
                trialEndDate?.ToString("MMMM d, yyyy") ?? "N/A"
            );

            await _emailSender.SendEmailAsync(contact.Email, subject, body);

            _logger.LogInformation(
                "Sent immediate trial activation email to {Email} for tenant {TenantId} (Edition: {Edition}, Days: {Days})",
                contact.Email,
                tenantId,
                editionName,
                daysRemaining
            );
        }
        catch (Exception ex)
        {
            // Email failure must NOT break the subscription flow
            _logger.LogWarning(
                ex,
                "Failed to send trial activation email for tenant {TenantId}",
                tenantId
            );
        }
    }

    /// <summary>
    /// Builds a premium HTML email for trial activation.
    /// </summary>
    private static string BuildTrialActivationEmail(
        string adminName,
        string tenantName,
        string editionName,
        int daysRemaining,
        string trialEndDate
    )
    {
        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; background: #0f172a; padding: 0; margin: 0;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">
                <div style="background: linear-gradient(135deg, #10b981 0%, #059669 50%, #047857 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <h1 style="color: #ffffff; font-size: 26px; font-weight: 700; margin: 0 0 8px;">Your Trial Has Started!</h1>
                  <p style="color: rgba(255,255,255,0.9); font-size: 15px; margin: 0;">{daysRemaining} days of full access to {editionName}</p>
                </div>
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{adminName}</strong>,<br/><br/>
                    Great news! The <strong>{editionName}</strong> trial for
                    <strong>{tenantName}</strong> is now active. You have full access to
                    all premium features for the next <strong>{daysRemaining} days</strong>.
                  </p>
                  <div style="background: #f0fdf4; border: 1px solid #bbf7d0; border-left: 4px solid #10b981; border-radius: 8px; padding: 20px; margin: 0 0 24px;">
                    <table style="width: 100%; border-collapse: collapse;">
                      <tr><td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Plan</td><td style="color: #111827; font-size: 13px; font-weight: 600; text-align: right;">{editionName}</td></tr>
                      <tr><td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Organization</td><td style="color: #111827; font-size: 13px; font-weight: 600; text-align: right;">{tenantName}</td></tr>
                      <tr><td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Trial Duration</td><td style="color: #111827; font-size: 13px; font-weight: 600; text-align: right;">{daysRemaining} days</td></tr>
                      <tr><td style="color: #6b7280; font-size: 13px; padding: 4px 0;">Expires On</td><td style="color: #111827; font-size: 13px; font-weight: 600; text-align: right;">{trialEndDate}</td></tr>
                    </table>
                  </div>
                  <h3 style="color: #111827; font-size: 16px; font-weight: 600; margin: 0 0 12px;">What's Included</h3>
                  <ul style="color: #374151; font-size: 14px; line-height: 2; padding-left: 20px; margin: 0 0 24px;">
                    <li>Full access to all <strong>{editionName}</strong> features</li>
                    <li>No credit card required during trial</li>
                    <li>Seamless upgrade to paid plan anytime</li>
                    <li>Your data is preserved after trial ends</li>
                  </ul>
                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    Questions? Reply to this email — our team is here to help.
                  </p>
                </div>
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">NEXORA Platform</p>
                </div>
              </div>
            </body>
            </html>
            """;
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CHANGE EDITION HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for ChangeEditionCommand ” swaps the base edition.</summary>
public sealed class ChangeEditionCommandHandler : ICommandHandler<ChangeEditionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionConstraintValidator _constraintValidator;
    private readonly ITenantHierarchyService _hierarchyService;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantResourceCountProvider _resourceCountProvider;
    private readonly ITrialSnapshotRepository _snapshotRepo;
    private readonly IDowngradeImpactValidator _downgradeValidator;
    private readonly IQuotaCounterProvisioner _quotaProvisioner;
    private readonly IOverflowPolicyExecutor _overflowExecutor;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ICurrencyExchangeService _currencyExchange;

    public ChangeEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ITenantHierarchyService hierarchyService,
        ICurrentUser currentUser,
        ITenantResourceCountProvider resourceCountProvider,
        ITrialSnapshotRepository snapshotRepo,
        IDowngradeImpactValidator downgradeValidator,
        IQuotaCounterProvisioner quotaProvisioner,
        IOverflowPolicyExecutor overflowExecutor,
        ISubscriptionPricingService pricingService,
        IEditionPromotionRepository promoRepo,
        IFeatureOverrideRepository overrideRepo,
        ICurrencyExchangeService currencyExchange
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _constraintValidator = constraintValidator;
        _hierarchyService = hierarchyService;
        _currentUser = currentUser;
        _resourceCountProvider = resourceCountProvider;
        _snapshotRepo = snapshotRepo;
        _downgradeValidator = downgradeValidator;
        _quotaProvisioner = quotaProvisioner;
        _overflowExecutor = overflowExecutor;
        _pricingService = pricingService;
        _promoRepo = promoRepo;
        _overrideRepo = overrideRepo;
        _currencyExchange = currencyExchange;
    }

    public async Task<Result> Handle(ChangeEditionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var newEditionId = _idEncryption.Decrypt(request.NewEditionId);

        if (tenantId == Guid.Empty || newEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");

        // Validate new edition
        var newEdition = await _editionRepo.GetByIdAsync(newEditionId, ct);
        if (newEdition == null || newEdition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (newEdition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        // â”€â”€ Billing Type Validation (per-edition controls) â”€â”€
        var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
            newEdition,
            request.NewType
        );
        if (billingTypeError != null)
            return billingTypeError;

        // â”€â”€ Downgrade Pre-Validation â”€â”€
        // Compare current resource counts against the new edition's limits.
        var impact = await _downgradeValidator.ValidateAsync(tenantId, newEditionId, ct);
        if (impact.HasOverflow)
        {
            if (newEdition.OverflowPolicy == OverflowPolicy.Block)
            {
                // Block mode: reject the change (original behavior)
                var overflowDetails = string.Join(
                    "; ",
                    impact.Overflows.Select(o =>
                        $"{_l.Entity(o.ResourceType)}: {o.CurrentCount}/{o.NewLimit}"
                    )
                );
                return Error.Validation(
                    ErrorCodes.DowngradeOverflow,
                    _l["subscription.downgradeOverflow", new { details = overflowDetails }]
                );
            }

            // Auto-execute the overflow policy (SoftDeactivate or GracefulFreeze)
            await _overflowExecutor.ExecuteAsync(tenantId, impact, newEdition.OverflowPolicy, ct);
        }

        // â”€â”€ Trial-once-per-edition validation â”€â”€
        if (request.NewType == SubscriptionType.Trial)
        {
            var history = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            var alreadyTrialed = history.Any(s =>
                s.EditionId == newEditionId && s.Type == SubscriptionType.Trial
            );
            if (alreadyTrialed)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "This tenant has already used a trial for this edition."
                );
        }

        // Child <= Parent Constraint Logic
        var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(tenantId, ct);
        var constraintResult = await _constraintValidator.ValidateEditionAssignmentAsync(
            parentTenantId,
            newEditionId,
            ct
        );
        if (constraintResult.IsFailure)
            return constraintResult.Error;

        // Find current base subscription (may be null after cancel/expiry)
        var currentBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);

        // If there IS an active subscription, validate it and cancel it
        if (currentBase != null)
        {
            if (currentBase.EditionId == newEditionId)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["subscription.alreadyOnEdition"]
                );

            // Cancel old subscription
            var trackedOld = await _subscriptionRepo.GetByIdAsync(currentBase.Id, ct);
            if (trackedOld != null)
            {
                // B6: Track pro-rata refund on old sub for audit trail
                var originalEndDate = trackedOld.EndDate;
                trackedOld.Status = SubscriptionStatus.Canceled;
                trackedOld.IsActive = false;
                trackedOld.EndDate = DateTime.UtcNow;
                trackedOld.RefundType = RefundType.ProRata;
                trackedOld.RefundedAt = DateTime.UtcNow;
                trackedOld.RefundReason = "Plan changed to new edition.";
                trackedOld.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                    trackedOld,
                    RefundType.ProRata,
                    null,
                    originalEndDate
                );
            }

            // â”€â”€ Soft-delete old overrides ” they belong to the old edition's features â”€â”€
            await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

            // â”€â”€ IMPORTANT: Flush soft-delete to DB so pricing query sees updated state â”€â”€
            await _unitOfWork.SaveChangesAsync(ct);
        }
        // If no active subscription (e.g. after cancel), we just assign a fresh one

        // â”€â”€ AUTO-CALCULATE EndDate for the new plan â”€â”€
        var calculatedEndDate = SubscriptionDateHelper.CalculateEndDate(
            request.NewType,
            trialDurationDays: newEdition.TrialDurationDays
        );

        // â”€â”€ CALCULATE PRICING (after override cleanup so stale overrides don't leak) â”€â”€
        var effectiveCurrency =
            request.Currency ?? currentBase?.Currency ?? Core.Domain.Enums.Currency.USD;
        var pricing = await _pricingService.CalculateAsync(
            newEditionId,
            effectiveCurrency,
            request.NewType,
            tenantId,
            ct
        );

        // â”€â”€ APPLY PROMOTION (by ID or by PromoCode) â”€â”€
        Guid? appliedPromoId = null;
        string? appliedPromotionName = null;
        decimal promoDiscount = 0;

        EditionPromotion? promo = null;

        // Path 1: PromotionId provided (auto-applied from dropdown)
        if (!string.IsNullOrWhiteSpace(request.PromotionId))
        {
            var promoIdGuid = _idEncryption.Decrypt(request.PromotionId);
            if (promoIdGuid != Guid.Empty)
                promo = await _promoRepo.GetByIdAsync(promoIdGuid, ct);
            if (promo == null || promo.IsDeleted || !promo.IsActive)
                return Error.Validation("INVALID_PROMOTION", "Invalid or inactive promotion.");

            // Validate promo code if the promotion requires one
            if (promo.RequiresCode)
            {
                // When admin selected promotion by ID, auto-resolve code from entity.
                // Only require manual code entry when no PromotionId was given (Path 2).
                var effectiveCode = !string.IsNullOrWhiteSpace(request.PromoCode)
                    ? request.PromoCode
                    : promo.PromoCode; // Auto-resolve from entity

                if (string.IsNullOrWhiteSpace(effectiveCode))
                    return Error.Validation(
                        "PROMO_CODE_REQUIRED",
                        "This promotion requires a promo code."
                    );
                if (
                    !string.Equals(
                        promo.PromoCode,
                        effectiveCode.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    return Error.Validation(
                        "INVALID_PROMO_CODE",
                        "The promo code entered is incorrect."
                    );
            }
        }
        // Path 2: PromoCode provided (manual entry)
        else if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            promo = await _promoRepo.GetByPromoCodeAsync(newEditionId, request.PromoCode, ct);
            if (promo == null)
                return Error.Validation("INVALID_PROMO_CODE", "Invalid or expired promo code.");
        }

        if (promo != null)
        {
            var now = DateTime.UtcNow;
            if (promo.ValidFrom.HasValue && now < promo.ValidFrom.Value)
                return Error.Validation("PROMO_NOT_STARTED", "This promotion has not started yet.");
            if (promo.ValidUntil.HasValue && now > promo.ValidUntil.Value)
                return Error.Validation("PROMO_EXPIRED", "This promotion has expired.");
            if (
                promo.MaxRedemptions.HasValue
                && promo.CurrentRedemptions >= promo.MaxRedemptions.Value
            )
                return Error.Validation(
                    "PROMO_LIMIT_REACHED",
                    "Promotion redemption limit reached."
                );
            if (promo.ApplicableCycle.HasValue)
            {
                var subBillingCycle = request.NewType switch
                {
                    SubscriptionType.Monthly => BillingCycle.Monthly,
                    SubscriptionType.Yearly => BillingCycle.Yearly,
                    SubscriptionType.Lifetime => BillingCycle.Lifetime,
                    _ => (BillingCycle?)null,
                };
                if (subBillingCycle != promo.ApplicableCycle.Value)
                    return Error.Validation(
                        "PROMO_CYCLE_MISMATCH",
                        $"This promotion only applies to {promo.ApplicableCycle} subscriptions."
                    );
            }

            if (promo.FirstTimeOnly) // B8: single query for both checks
            {
                var promoHistory = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);

                if (promo.FirstTimeOnly)
                {
                    var hasPriorSub = promoHistory.Any(s => s.EditionId == newEditionId);
                    if (hasPriorSub)
                        return Error.Validation(
                            "PROMO_FIRST_TIME_ONLY",
                            "This promotion is only available for first-time subscribers to this edition."
                        );
                }

                var alreadyUsed = promoHistory.Any(s => s.AppliedPromotionId == promo.Id);
                if (alreadyUsed)
                    return Error.Validation(
                        "PROMO_ALREADY_USED",
                        "This promotion has already been used on this tenant."
                    );
            }

            // A2: Calculate discount ” convert FixedAmount from promo currency to subscription currency
            if (promo.Type == PromotionType.Percentage)
            {
                promoDiscount = pricing.TotalAmount * (promo.DiscountValue / 100m);
            }
            else // FixedAmount
            {
                var promoAmount = promo.DiscountValue;
                if (
                    promo.DiscountCurrency.HasValue
                    && promo.DiscountCurrency.Value != pricing.Currency
                )
                {
                    promoAmount = await _currencyExchange.ConvertAsync(
                        promo.DiscountValue,
                        promo.DiscountCurrency.Value,
                        pricing.Currency
                    );
                }
                promoDiscount = Math.Min(promoAmount, pricing.TotalAmount);
            }

            promoDiscount = Math.Round(promoDiscount, 2);
            appliedPromoId = promo.Id;
            appliedPromotionName = promo.Name;
            promo.CurrentRedemptions++;
        }

        var newSubscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = newEditionId,
            Type = request.NewType,
            Status = request.NewType switch
            {
                SubscriptionType.Trial => SubscriptionStatus.Trialing,
                // Free editions (zero amount) are immediately Active
                _ when pricing.TotalAmount <= 0 => SubscriptionStatus.Active,
                // Paid plans require payment confirmation before activation
                _ => SubscriptionStatus.PendingPayment,
            },
            StartDate = DateTime.UtcNow,
            EndDate = calculatedEndDate,
            TrialEndsAt = request.NewType == SubscriptionType.Trial ? calculatedEndDate : null,
            GracePeriodEndsAt =
                calculatedEndDate.HasValue && newEdition.GracePeriodDays > 0
                    ? calculatedEndDate.Value.AddDays(newEdition.GracePeriodDays)
                    : null,
            IsActive = request.NewType == SubscriptionType.Trial || pricing.TotalAmount <= 0,
            // â”€â”€ Pricing fields â”€â”€
            Currency = pricing.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = pricing.TotalAmount - promoDiscount,
            TotalAmountUsd = pricing.TotalAmountUsd - (promoDiscount * pricing.ExchangeRateToUsd),
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
            // â”€â”€ Promotion tracking â”€â”€
            AppliedPromotionId = appliedPromoId,
            AppliedPromoCode = promo?.PromoCode,
            AppliedPromotionName = appliedPromotionName,
            PromotionDiscount = promoDiscount,
            // A1: Track when promo expires (based on DurationDays)
            PromotionExpiresAt =
                promo != null && promo.DurationDays > 0
                    ? DateTime.UtcNow.AddDays(promo.DurationDays)
                    : null,
            ExpiryBehavior = request.ExpiryBehavior, // G3: use caller-specified expiry behavior
        };

        await _subscriptionRepo.AddAsync(newSubscription, ct);

        // Capture trial snapshot for overflow detection on trial expiry
        if (request.NewType == SubscriptionType.Trial)
        {
            var snapshot = new TrialSnapshot
            {
                Id = Guid.NewGuid(),
                SubscriptionId = newSubscription.Id,
                TenantId = tenantId,
                AdminCount = await _resourceCountProvider.GetAdminCountAsync(tenantId, ct),
                RoleCount = await _resourceCountProvider.GetRoleCountAsync(tenantId, ct),
                SubTenantCount = await _resourceCountProvider.GetSubTenantCountAsync(tenantId, ct),
                UserGroupCount = await _resourceCountProvider.GetUserGroupCountAsync(tenantId, ct),
                CapturedAt = DateTime.UtcNow,
            };
            await _snapshotRepo.AddAsync(snapshot, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache
        _featureCache.InvalidateTenant(tenantId);

        // Publish event to sync permissions ” ONLY if subscription is immediately active
        // PendingPayment subscriptions will get their permissions granted via webhook after payment
        var effectiveFeatures = new Dictionary<string, string>();
        if (newSubscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing)
        {
            var newEditionWithFeatures = await _editionRepo.GetWithFeaturesAsync(newEdition.Id, ct);
            var editionFeatures = newEditionWithFeatures?.Features ?? new List<EditionFeature>();
            foreach (var ef in editionFeatures)
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }

            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: tenantId,
                        EditionId: newEdition.Id,
                        EditionName: newEdition.Name,
                        EndDate: newSubscription.EndDate,
                        EffectiveFeatures: effectiveFeatures,
                        AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                        BundleExpansions: null
                    )
                ),
                ct
            );
        }

        // If there was no active subscription (reassigning after cancel/expiry),
        // publish a Resume event to reactivate the tenant and all its admins
        // C-1 FIX: ONLY if the new subscription is immediately active (not PendingPayment)
        if (
            currentBase == null
            && newSubscription.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
        )
        {
            await _publisher.Publish(
                new DomainEventNotification<SubscriptionResumedEvent>(
                    new SubscriptionResumedEvent(TenantId: tenantId)
                ),
                ct
            );
        }

        // Provision QuotaCounter rows based on new edition features and AdminPoolMode
        await _quotaProvisioner.ProvisionAsync(tenantId, effectiveFeatures, parentTenantId, ct);

        return Result.Success();
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// RENEW SUBSCRIPTION HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for RenewSubscriptionCommand ” extends subscription period.</summary>
public sealed class RenewSubscriptionCommandHandler : ICommandHandler<RenewSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingService _pricingService;

    public RenewSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionPricingService pricingService
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _pricingService = pricingService;
    }

    public async Task<Result> Handle(RenewSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Can only renew Active or Trialing subscriptions
        if (
            subscription.Status != SubscriptionStatus.Active
            && subscription.Status != SubscriptionStatus.Trialing
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotRenewInactive"]
            );

        // B1: Validate the new billing type is allowed by the edition
        var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
        if (edition != null)
        {
            var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
                edition,
                request.NewType
            );
            if (billingTypeError != null)
                return billingTypeError;
        }

        // â”€â”€ B2: CREATE NEW ROW instead of in-place overwrite (Stripe pattern) â”€â”€
        // This preserves a complete revenue audit trail per billing cycle.

        // Get the tracked old entity to mark it Expired
        var oldTracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (oldTracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Mark old subscription as Expired (natural lifecycle end)
        oldTracked.Status = SubscriptionStatus.Expired;
        oldTracked.IsActive = false;

        // â”€â”€ RECALCULATE PRICING at current edition rates â”€â”€
        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            request.NewType,
            tenantId,
            ct
        );

        // A1: Check if promotional discount has expired
        var carryPromoDiscount = subscription.PromotionDiscount;
        DateTime? carryPromoExpiresAt = subscription.PromotionExpiresAt;
        Guid? carryPromoId = subscription.AppliedPromotionId;
        string? carryPromoCode = subscription.AppliedPromoCode;
        string? carryPromoName = subscription.AppliedPromotionName;

        if (
            carryPromoDiscount > 0
            && carryPromoExpiresAt.HasValue
            && DateTime.UtcNow > carryPromoExpiresAt.Value
        )
        {
            // Promo has expired ” do NOT carry forward
            carryPromoDiscount = 0;
            carryPromoExpiresAt = null;
        }

        var totalAmount = pricing.TotalAmount;
        var totalAmountUsd = pricing.TotalAmountUsd;
        if (carryPromoDiscount > 0)
        {
            totalAmount = Math.Max(0, totalAmount - carryPromoDiscount);
            totalAmountUsd = Math.Max(
                0,
                Math.Round(
                    pricing.TotalAmountUsd - (carryPromoDiscount * pricing.ExchangeRateToUsd),
                    2
                )
            );
        }

        // Calculate new end date ” extend from current EndDate (or now if expired)
        var newEndDate = SubscriptionDateHelper.CalculateRenewalEndDate(
            request.NewType,
            subscription.EndDate
        );

        // Create the new renewal subscription row
        var renewed = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = subscription.EditionId,
            Type = request.NewType,
            // C-3 FIX: Paid renewals require payment confirmation before activation
            Status =
                totalAmount > 0 ? SubscriptionStatus.PendingPayment : SubscriptionStatus.Active,
            IsActive = totalAmount <= 0,
            StartDate = DateTime.UtcNow,
            EndDate = newEndDate,
            TrialEndsAt = null, // Renewing always makes it Active
            GracePeriodEndsAt =
                newEndDate.HasValue && edition != null && edition.GracePeriodDays > 0
                    ? newEndDate.Value.AddDays(edition.GracePeriodDays)
                    : null,
            ExpiryBehavior = subscription.ExpiryBehavior,
            Currency = subscription.Currency,
            BaseAmount = pricing.BaseAmount,
            AdjustmentAmount = pricing.AdjustmentAmount,
            TotalAmount = totalAmount,
            TotalAmountUsd = totalAmountUsd,
            ExchangeRateToUsd = pricing.ExchangeRateToUsd,
            // Carry forward promotion if still valid
            AppliedPromotionId = carryPromoDiscount > 0 ? carryPromoId : null,
            AppliedPromoCode = carryPromoDiscount > 0 ? carryPromoCode : null,
            AppliedPromotionName = carryPromoDiscount > 0 ? carryPromoName : null,
            PromotionDiscount = carryPromoDiscount,
            PromotionExpiresAt = carryPromoExpiresAt,
            // E1: Fresh concurrency stamp
            ConcurrencyStamp = Guid.NewGuid(),
        };

        await _subscriptionRepo.AddAsync(renewed, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        return Result.Success();
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CONVERT TRIAL HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for ConvertTrialCommand ” converts trial to a real paid plan.</summary>
public sealed class ConvertTrialCommandHandler : ICommandHandler<ConvertTrialCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingService _pricingService;

    public ConvertTrialCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionPricingService pricingService
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _pricingService = pricingService;
    }

    public async Task<Result> Handle(ConvertTrialCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Can only convert Trial subscriptions
        if (subscription.Type != SubscriptionType.Trial)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.onlyTrialCanConvert"]
            );

        // Cannot convert to Trial again
        if (request.NewType == SubscriptionType.Trial)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotConvertToTrial"]
            );

        // Get tracked entity
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // â”€â”€ CALCULATE PRICING (trials had $0 pricing, now we need real pricing) â”€â”€
        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            request.NewType,
            tenantId,
            ct
        );

        // Convert: new type, new dates calculated from NOW
        // Paid plans require payment confirmation; free plans are immediately Active
        tracked.Type = request.NewType;
        tracked.Status =
            pricing.TotalAmount <= 0
                ? SubscriptionStatus.Active
                : SubscriptionStatus.PendingPayment;
        tracked.IsActive = pricing.TotalAmount <= 0; // Only active if free
        tracked.StartDate = DateTime.UtcNow; // Restart the clock
        tracked.EndDate = SubscriptionDateHelper.CalculateEndDate(request.NewType);
        tracked.TrialEndsAt = null; // Clear trial marker

        // â”€â”€ Pricing fields â”€â”€
        tracked.Currency = pricing.Currency;
        tracked.BaseAmount = pricing.BaseAmount;
        tracked.AdjustmentAmount = pricing.AdjustmentAmount;
        tracked.TotalAmount = pricing.TotalAmount;
        tracked.TotalAmountUsd = pricing.TotalAmountUsd;
        tracked.ExchangeRateToUsd = pricing.ExchangeRateToUsd;

        // â”€â”€ PRESERVE existing promotion ” subtract stored discount â”€â”€
        if (tracked.PromotionDiscount > 0)
        {
            tracked.TotalAmount = Math.Max(0, tracked.TotalAmount - tracked.PromotionDiscount);
            tracked.TotalAmountUsd = Math.Max(
                0,
                Math.Round(
                    pricing.TotalAmountUsd
                        - (tracked.PromotionDiscount * tracked.ExchangeRateToUsd),
                    2
                )
            );
        }

        // Recalculate GracePeriodEndsAt for the paid plan
        var edition = await _editionRepo.GetByIdAsync(tracked.EditionId, ct);
        tracked.GracePeriodEndsAt =
            tracked.EndDate.HasValue && edition != null && edition.GracePeriodDays > 0
                ? tracked.EndDate.Value.AddDays(edition.GracePeriodDays)
                : null;

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        return Result.Success();
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SUSPEND / RESUME / CANCEL HANDLERS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for SuspendSubscriptionCommand ” admin suspends a subscription.</summary>
public sealed class SuspendSubscriptionCommandHandler : ICommandHandler<SuspendSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionRepository _editionRepo;
    private readonly ILogger<SuspendSubscriptionCommandHandler> _logger;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;

    public SuspendSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionRepository editionRepo,
        ILogger<SuspendSubscriptionCommandHandler> logger,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _editionRepo = editionRepo;
        _logger = logger;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
    }

    public async Task<Result> Handle(SuspendSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status == SubscriptionStatus.Suspended)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadySuspended"]
            );

        if (
            subscription.Status == SubscriptionStatus.Canceled
            || subscription.Status == SubscriptionStatus.Expired
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotSuspendExpired"]
            );

        // â”€â”€ FALLBACK DOWNGRADE LOGIC â”€â”€
        if (request.UseFallback)
        {
            // Load edition with fallback info
            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            if (edition?.FallbackEditionId != null)
            {
                var fallbackEdition = await _editionRepo.GetByIdAsync(
                    edition.FallbackEditionId.Value,
                    ct
                );
                if (
                    fallbackEdition != null
                    && !fallbackEdition.IsDeleted
                    && !fallbackEdition.IsRetired
                )
                {
                    // Cancel current subscription
                    var trackedCurrent = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
                    if (trackedCurrent != null)
                    {
                        // â”€â”€ Save original EndDate BEFORE mutation for pro-rata calc â”€â”€
                        var originalEndDate = trackedCurrent.EndDate;

                        trackedCurrent.Status = SubscriptionStatus.Canceled;
                        trackedCurrent.EndDate = DateTime.UtcNow;

                        // Track refund on the original subscription being canceled
                        if (request.RefundType != RefundType.None)
                        {
                            trackedCurrent.RefundType = request.RefundType;
                            trackedCurrent.RefundedAt = DateTime.UtcNow;
                            trackedCurrent.RefundReason = request.Reason;
                            trackedCurrent.RefundAmount =
                                SubscriptionDateHelper.ResolveRefundAmount(
                                    trackedCurrent,
                                    request.RefundType,
                                    request.CustomRefundAmount,
                                    originalEndDate
                                );
                        }
                    }

                    // â”€â”€ Soft-delete overrides AND cost adjustments (fallback = new edition, old overrides invalid) â”€â”€
                    await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

                    // â”€â”€ IMPORTANT: Flush soft-delete to DB so pricing query sees updated state â”€â”€
                    await _unitOfWork.SaveChangesAsync(ct);

                    // Calculate pricing for the fallback edition
                    var fbPricing = await _pricingService.CalculateAsync(
                        fallbackEdition.Id,
                        subscription.Currency,
                        SubscriptionType.Lifetime,
                        tenantId,
                        ct
                    );

                    // Create new Lifetime subscription on fallback edition
                    var fallbackSub = new TenantSubscription
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        EditionId = fallbackEdition.Id,
                        Type = SubscriptionType.Lifetime,
                        Status = SubscriptionStatus.Active,
                        StartDate = DateTime.UtcNow,
                        EndDate = null, // Lifetime = no end
                        IsActive = true,
                        ExpiryBehavior = ExpiryBehavior.Suspend, // Fallback plan suspends on next downgrade
                        // Pricing
                        Currency = fbPricing.Currency,
                        BaseAmount = fbPricing.BaseAmount,
                        AdjustmentAmount = fbPricing.AdjustmentAmount,
                        TotalAmount = fbPricing.TotalAmount,
                        TotalAmountUsd = fbPricing.TotalAmountUsd,
                        ExchangeRateToUsd = fbPricing.ExchangeRateToUsd,
                        // Downgrade tracking (?? preserves original plan through cascading downgrades)
                        DowngradedFromEditionId =
                            subscription.DowngradedFromEditionId ?? subscription.EditionId,
                        DowngradedFromType = subscription.DowngradedFromType ?? subscription.Type,
                        DowngradedFromEndDate =
                            subscription.DowngradedFromEndDate ?? subscription.EndDate,
                        DowngradedAt = subscription.DowngradedAt ?? DateTime.UtcNow,
                        // â”€â”€ CARRY PROMOTION from old sub so Restore can recover it â”€â”€
                        AppliedPromotionId = trackedCurrent?.AppliedPromotionId,
                        AppliedPromoCode = trackedCurrent?.AppliedPromoCode,
                        AppliedPromotionName = trackedCurrent?.AppliedPromotionName,
                        PromotionDiscount = trackedCurrent?.PromotionDiscount ?? 0m,
                    };

                    await _subscriptionRepo.AddAsync(fallbackSub, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                    _featureCache.InvalidateTenant(tenantId);

                    _logger.LogInformation(
                        "Subscription for tenant {TenantId} downgraded to fallback edition {FallbackEditionId}. Reason: {Reason}",
                        tenantId,
                        fallbackEdition.Id,
                        request.Reason
                    );

                    // Publish event to sync permissions to fallback edition features
                    var fallbackWithFeatures = await _editionRepo.GetWithFeaturesAsync(
                        fallbackEdition.Id,
                        ct
                    );
                    var features = new Dictionary<string, string>();
                    foreach (var ef in fallbackWithFeatures?.Features ?? new List<EditionFeature>())
                    {
                        if (!string.IsNullOrEmpty(ef.Feature?.Name))
                            features[ef.Feature.Name] = ef.Value;
                    }

                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: tenantId,
                                EditionId: fallbackEdition.Id,
                                EditionName: fallbackEdition.Name,
                                EndDate: null,
                                EffectiveFeatures: features,
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );

                    return Result.Success();
                }
            }
            // If no valid fallback found, fall through to normal suspend
        }

        // â”€â”€ NORMAL SUSPEND (existing behavior) â”€â”€
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        tracked.Status = SubscriptionStatus.Suspended;
        tracked.IsActive = false; // G2: mark inactive on suspend
        tracked.SuspensionReason = request.Reason;

        // â”€â”€ Track refund â”€â”€
        if (request.RefundType != RefundType.None)
        {
            tracked.RefundType = request.RefundType;
            tracked.RefundedAt = DateTime.UtcNow;
            tracked.RefundReason = request.Reason;
            tracked.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                tracked,
                request.RefundType,
                request.CustomRefundAmount
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogWarning(
            "Subscription {SubscriptionId} for tenant {TenantId} SUSPENDED. Reason: {Reason}",
            tracked.Id,
            tenantId,
            request.Reason
        );

        // Publish event to deactivate all tenant admins
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(TenantId: tenantId, Reason: request.Reason)
            ),
            ct
        );

        // C3: Publish event to clear feature permissions (no features active during suspension)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    SubscriptionStatus: "Suspended",
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}

/// <summary>Handler for ResumeSubscriptionCommand ” lifts suspension or restores from downgrade.</summary>
public sealed class ResumeSubscriptionCommandHandler : ICommandHandler<ResumeSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ILogger<ResumeSubscriptionCommandHandler> _logger;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;

    public ResumeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ILogger<ResumeSubscriptionCommandHandler> logger,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _logger = logger;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
    }

    public async Task<Result> Handle(ResumeSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        // â”€â”€ PATH 1: RESTORE FROM DOWNGRADE â”€â”€
        // Check if the active subscription is a downgraded fallback (Active + DowngradedFromEditionId)
        var activeBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (activeBase?.DowngradedFromEditionId != null)
        {
            return await RestoreFromDowngradeAsync(activeBase, tenantId, request.OverrideType, ct);
        }

        // â”€â”€ PATH 2: RESUME FROM SUSPEND (existing behavior) â”€â”€
        var subscription = activeBase;
        if (subscription == null)
        {
            // Look for suspended subscriptions (GetActiveBaseAsync only returns Active/Trialing)
            var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            subscription = allSubs
                .Where(s => s.Status == SubscriptionStatus.Suspended && !s.IsDeleted)
                .OrderByDescending(s => s.StartDate)
                .FirstOrDefault();
        }

        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status != SubscriptionStatus.Suspended)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.onlyCanResumeSuspended"]
            );

        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Check if subscription has expired while suspended
        if (tracked.EndDate.HasValue && tracked.EndDate.Value < DateTime.UtcNow)
        {
            tracked.Status = SubscriptionStatus.Expired;
            await _unitOfWork.SaveChangesAsync(ct);
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.expiredWhileSuspended"]
            );
        }

        tracked.Status = tracked.TrialEndsAt.HasValue
            ? SubscriptionStatus.Trialing
            : SubscriptionStatus.Active;
        tracked.SuspensionReason = null;

        tracked.IsActive = true; // G2: re-activate on resume

        // NOTE: Refund tracking is PRESERVED on resume ” the refund was already
        // issued during suspension and must remain in history for revenue reports.

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        // Publish event to reactivate all tenant admins and clear tenant suspension
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionResumedEvent>(
                new SubscriptionResumedEvent(TenantId: tenantId)
            ),
            ct
        );

        // C1: Re-sync permissions ” publish SubscriptionChangedEvent with current edition features
        var edition = await _editionRepo.GetWithFeaturesAsync(tracked.EditionId, ct);
        var effectiveFeatures = new Dictionary<string, string>();
        if (edition?.Features != null)
        {
            foreach (var ef in edition.Features)
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }
        }

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: tracked.EditionId,
                    EditionName: edition?.Name,
                    EndDate: tracked.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }

    /// <summary>
    /// Restores a tenant from a downgraded fallback plan to their original plan.
    /// Cancels the fallback sub and creates a new sub on the original edition.
    /// </summary>
    private async Task<Result> RestoreFromDowngradeAsync(
        TenantSubscription fallbackSub,
        Guid tenantId,
        SubscriptionType? overrideType,
        CancellationToken ct
    )
    {
        // Validate original edition still exists and is available
        var originalEdition = await _editionRepo.GetByIdAsync(
            fallbackSub.DowngradedFromEditionId!.Value,
            ct
        );
        if (originalEdition == null || originalEdition.IsDeleted || originalEdition.IsRetired)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Original edition is no longer available. Please assign a new plan instead."
            );
        }

        var restoreType =
            overrideType ?? fallbackSub.DowngradedFromType ?? SubscriptionType.Monthly;

        // Calculate end date based on subscription type
        DateTime? endDate = restoreType switch
        {
            SubscriptionType.Monthly => DateTime.UtcNow.AddMonths(1),
            SubscriptionType.Yearly => DateTime.UtcNow.AddYears(1),
            SubscriptionType.Lifetime => null,
            _ => DateTime.UtcNow.AddMonths(1), // Default to monthly
        };

        // Cancel the fallback subscription
        var trackedFallback = await _subscriptionRepo.GetByIdAsync(fallbackSub.Id, ct);
        if (trackedFallback != null)
        {
            trackedFallback.Status = SubscriptionStatus.Canceled;
            trackedFallback.EndDate = DateTime.UtcNow;
        }

        // â”€â”€ UNDELETE soft-deleted overrides before pricing â”€â”€
        // These were soft-deleted during cancel/suspend fallback and need to be recovered
        await _overrideRepo.UndeleteByTenantAsync(tenantId, ct);

        // â”€â”€ IMPORTANT: Flush undelete to DB so pricing query sees restored overrides â”€â”€
        await _unitOfWork.SaveChangesAsync(ct);

        // â”€â”€ Find the original subscription to revive it rather than creating a new one (prevents duplicate revenue KPIs) â”€â”€
        var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var originalSubInfo = allSubs
            .Where(s =>
                s.EditionId == originalEdition.Id && s.Status == SubscriptionStatus.Canceled
            )
            .OrderByDescending(s => s.DowngradedAt ?? s.EndDate ?? DateTime.MinValue)
            .FirstOrDefault();

        TenantSubscription? originalSub = null;
        if (originalSubInfo != null)
        {
            originalSub = await _subscriptionRepo.GetByIdAsync(originalSubInfo.Id, ct);
        }

        if (originalSub != null)
        {
            // â”€â”€ REVIVE EXISTING SUBSCRIPTION â”€â”€
            originalSub.Status = SubscriptionStatus.Active;
            originalSub.IsActive = true; // G2: re-activate on restore
            originalSub.Type = restoreType;
            originalSub.StartDate = DateTime.UtcNow; // A4: reset start date for new billing period
            originalSub.EndDate = endDate; // Start a new billing cycle as requested
            originalSub.ExpiryBehavior = ExpiryBehavior.Fallback;

            originalSub.GracePeriodEndsAt =
                endDate.HasValue && originalEdition.GracePeriodDays > 0
                    ? endDate.Value.AddDays(originalEdition.GracePeriodDays)
                    : null;

            // Clear downgrade tracking
            originalSub.DowngradedAt = null;
            originalSub.DowngradedFromEditionId = null;
            originalSub.DowngradedFromType = null;
            originalSub.DowngradedFromEndDate = null;

            // We do NOT modify TotalAmount/TotalAmountUsd so that Gross Revenue remains accurate (only collected once).
            // MRR will inherently remain correct because TotalAmountUsd exists.
        }
        else
        {
            // â”€â”€ CALCULATE PRICING for the restored edition (fallback if original not found) â”€â”€
            var restorePricing = await _pricingService.CalculateAsync(
                originalEdition.Id,
                fallbackSub.Currency,
                restoreType,
                tenantId,
                ct
            );

            // Create new subscription on the original edition
            var restoredSub = new TenantSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EditionId = originalEdition.Id,
                Type = restoreType,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow,
                EndDate = endDate,
                IsActive = true,
                ExpiryBehavior = ExpiryBehavior.Fallback,
                GracePeriodEndsAt =
                    endDate.HasValue && originalEdition.GracePeriodDays > 0
                        ? endDate.Value.AddDays(originalEdition.GracePeriodDays)
                        : null,
                // Pricing
                Currency = restorePricing.Currency,
                BaseAmount = restorePricing.BaseAmount,
                AdjustmentAmount = restorePricing.AdjustmentAmount,
                TotalAmount = restorePricing.TotalAmount,
                TotalAmountUsd = restorePricing.TotalAmountUsd,
                ExchangeRateToUsd = restorePricing.ExchangeRateToUsd,
                // Preserve Promotion
                AppliedPromotionId = trackedFallback?.AppliedPromotionId,
                AppliedPromoCode = trackedFallback?.AppliedPromoCode,
                AppliedPromotionName = trackedFallback?.AppliedPromotionName,
                PromotionDiscount = trackedFallback?.PromotionDiscount ?? 0m,
            };

            if (restoredSub.PromotionDiscount > 0)
            {
                restoredSub.TotalAmount = Math.Max(
                    0,
                    restoredSub.TotalAmount - restoredSub.PromotionDiscount
                );
                restoredSub.TotalAmountUsd = Math.Max(
                    0,
                    Math.Round(
                        restorePricing.TotalAmountUsd
                            - (restoredSub.PromotionDiscount * restoredSub.ExchangeRateToUsd),
                        2
                    )
                );
            }

            await _subscriptionRepo.AddAsync(restoredSub, ct);
        }
        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogInformation(
            "Subscription for tenant {TenantId} restored from fallback to original edition {EditionId} ({Type})",
            tenantId,
            originalEdition.Id,
            restoreType
        );

        // Publish SubscriptionChangedEvent to re-sync permissions with the original edition
        var editionWithFeatures = await _editionRepo.GetWithFeaturesAsync(originalEdition.Id, ct);
        var features = new Dictionary<string, string>();
        foreach (var ef in editionWithFeatures?.Features ?? new List<EditionFeature>())
        {
            if (!string.IsNullOrEmpty(ef.Feature?.Name))
                features[ef.Feature.Name] = ef.Value;
        }

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: originalEdition.Id,
                    EditionName: originalEdition.Name,
                    EndDate: endDate,
                    EffectiveFeatures: features,
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}

/// <summary>Handler for CancelSubscriptionCommand ” permanently cancels.</summary>
public sealed class CancelSubscriptionCommandHandler : ICommandHandler<CancelSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionRepository _editionRepo;
    private readonly ILogger<CancelSubscriptionCommandHandler> _logger;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IEditionPromotionRepository _promoRepo;

    public CancelSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionRepository editionRepo,
        ILogger<CancelSubscriptionCommandHandler> logger,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo,
        IEditionPromotionRepository promoRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _editionRepo = editionRepo;
        _logger = logger;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
        _promoRepo = promoRepo;
    }

    public async Task<Result> Handle(CancelSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
        {
            // Also look for suspended subscriptions
            var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            subscription = allSubs
                .Where(s => s.Status == SubscriptionStatus.Suspended && !s.IsDeleted)
                .OrderByDescending(s => s.StartDate)
                .FirstOrDefault();
        }

        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );

        // â”€â”€ FALLBACK DOWNGRADE LOGIC â”€â”€
        if (request.UseFallback)
        {
            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            if (edition?.FallbackEditionId != null)
            {
                var fallbackEdition = await _editionRepo.GetByIdAsync(
                    edition.FallbackEditionId.Value,
                    ct
                );
                if (
                    fallbackEdition != null
                    && !fallbackEdition.IsDeleted
                    && !fallbackEdition.IsRetired
                )
                {
                    // Cancel current subscription
                    var trackedCurrent = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
                    if (trackedCurrent != null)
                    {
                        // â”€â”€ Save original EndDate BEFORE mutation for pro-rata calc â”€â”€
                        var fbOriginalEndDate = trackedCurrent.EndDate;

                        trackedCurrent.Status = SubscriptionStatus.Canceled;
                        trackedCurrent.EndDate = DateTime.UtcNow;

                        // Track refund on the original subscription
                        if (request.RefundType != RefundType.None)
                        {
                            trackedCurrent.RefundType = request.RefundType;
                            trackedCurrent.RefundedAt = DateTime.UtcNow;
                            trackedCurrent.RefundReason = request.Reason;
                            trackedCurrent.RefundAmount =
                                SubscriptionDateHelper.ResolveRefundAmount(
                                    trackedCurrent,
                                    request.RefundType,
                                    request.CustomRefundAmount,
                                    fbOriginalEndDate
                                );
                        }
                    }

                    // â”€â”€ Soft-delete overrides AND their cost adjustments (tracked, not AsNoTracking) â”€â”€
                    await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

                    // â”€â”€ IMPORTANT: Flush soft-delete to DB so pricing query sees updated state â”€â”€
                    await _unitOfWork.SaveChangesAsync(ct);

                    // Calculate pricing for the fallback edition
                    var cfbPricing = await _pricingService.CalculateAsync(
                        fallbackEdition.Id,
                        subscription.Currency,
                        SubscriptionType.Lifetime,
                        tenantId,
                        ct
                    );

                    // Create new Lifetime subscription on fallback edition
                    var fallbackSub = new TenantSubscription
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        EditionId = fallbackEdition.Id,
                        Type = SubscriptionType.Lifetime,
                        Status = SubscriptionStatus.Active,
                        StartDate = DateTime.UtcNow,
                        EndDate = null,
                        IsActive = true,
                        ExpiryBehavior = ExpiryBehavior.Suspend,
                        // Pricing
                        Currency = cfbPricing.Currency,
                        BaseAmount = cfbPricing.BaseAmount,
                        AdjustmentAmount = cfbPricing.AdjustmentAmount,
                        TotalAmount = cfbPricing.TotalAmount,
                        TotalAmountUsd = cfbPricing.TotalAmountUsd,
                        ExchangeRateToUsd = cfbPricing.ExchangeRateToUsd,
                        // Downgrade tracking (?? preserves original plan through cascading downgrades)
                        DowngradedFromEditionId =
                            subscription.DowngradedFromEditionId ?? subscription.EditionId,
                        DowngradedFromType = subscription.DowngradedFromType ?? subscription.Type,
                        DowngradedFromEndDate =
                            subscription.DowngradedFromEndDate ?? subscription.EndDate,
                        DowngradedAt = subscription.DowngradedAt ?? DateTime.UtcNow,
                        // â”€â”€ CARRY PROMOTION from old sub so Restore can recover it â”€â”€
                        AppliedPromotionId = trackedCurrent?.AppliedPromotionId,
                        AppliedPromoCode = trackedCurrent?.AppliedPromoCode,
                        AppliedPromotionName = trackedCurrent?.AppliedPromotionName,
                        PromotionDiscount = trackedCurrent?.PromotionDiscount ?? 0m,
                    };

                    await _subscriptionRepo.AddAsync(fallbackSub, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                    _featureCache.InvalidateTenant(tenantId);

                    _logger.LogInformation(
                        "Subscription for tenant {TenantId} canceled and downgraded to fallback edition {FallbackEditionId}. Reason: {Reason}",
                        tenantId,
                        fallbackEdition.Id,
                        request.Reason ?? "No reason"
                    );

                    // Publish event to sync permissions to fallback edition features
                    var fallbackWithFeatures = await _editionRepo.GetWithFeaturesAsync(
                        fallbackEdition.Id,
                        ct
                    );
                    var features = new Dictionary<string, string>();
                    foreach (var ef in fallbackWithFeatures?.Features ?? new List<EditionFeature>())
                    {
                        if (!string.IsNullOrEmpty(ef.Feature?.Name))
                            features[ef.Feature.Name] = ef.Value;
                    }

                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: tenantId,
                                EditionId: fallbackEdition.Id,
                                EditionName: fallbackEdition.Name,
                                EndDate: null,
                                EffectiveFeatures: features,
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );

                    return Result.Success();
                }
            }
            // If no valid fallback found, fall through to normal cancel
        }

        // â”€â”€ NORMAL CANCEL (existing behavior) â”€â”€
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // â”€â”€ Save original EndDate BEFORE mutation for pro-rata calc â”€â”€
        var originalEndDate = tracked.EndDate;

        tracked.Status = SubscriptionStatus.Canceled;
        tracked.IsActive = false; // G2: mark inactive on cancel
        tracked.EndDate = DateTime.UtcNow;

        // â”€â”€ Track refund â”€â”€
        if (request.RefundType != RefundType.None)
        {
            tracked.RefundType = request.RefundType;
            tracked.RefundedAt = DateTime.UtcNow;
            tracked.RefundReason = request.Reason;
            tracked.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                tracked,
                request.RefundType,
                request.CustomRefundAmount,
                originalEndDate
            );
        }

        // B7: Decrement promo CurrentRedemptions so the slot is freed
        if (tracked.AppliedPromotionId.HasValue)
        {
            var promo = await _promoRepo.GetByIdAsync(tracked.AppliedPromotionId.Value, ct);
            if (promo != null && promo.CurrentRedemptions > 0)
            {
                promo.CurrentRedemptions--;
            }
        }

        // â”€â”€ Soft-delete all tenant overrides AND their cost adjustments (tracked, not AsNoTracking) â”€â”€
        var deletedCount = await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogWarning(
            "Subscription {SubscriptionId} for tenant {TenantId} CANCELED. Reason: {Reason}. {OverrideCount} override(s) soft-deleted.",
            tracked.Id,
            tenantId,
            request.Reason ?? "No reason provided",
            deletedCount
        );

        // Publish event to clear permissions (no edition active anymore)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(TenantId: tenantId, Reason: request.Reason)
            ),
            ct
        );

        // Publish subscription changed event to clear feature permissions
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// REVOKE SUBSCRIPTION HANDLER (legacy ” kept for backward compat)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Handler for RevokeSubscriptionCommand ” cancels a subscription by ID.</summary>
public sealed class RevokeSubscriptionCommandHandler : ICommandHandler<RevokeSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ICurrentUser _currentUser;

    public RevokeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IFeatureOverrideRepository overrideRepo,
        ICurrentUser currentUser
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _overrideRepo = overrideRepo;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(RevokeSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.SubscriptionId);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // G4: Verify the caller has access to this tenant's subscription
        if (_currentUser.TenantId != Guid.Empty && subscription.TenantId != _currentUser.TenantId)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this subscription."
            );

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false; // G2: mark inactive on revoke
        subscription.EndDate = DateTime.UtcNow;

        // B5: Track full refund by default on admin revocation (for revenue reporting)
        subscription.RefundType = RefundType.Full;
        subscription.RefundedAt = DateTime.UtcNow;
        subscription.RefundReason = "Admin revocation";
        subscription.RefundAmount = subscription.TotalAmount;

        // â”€â”€ Soft-delete all tenant overrides AND their cost adjustments â”€â”€
        await _overrideRepo.SoftDeleteByTenantAsync(subscription.TenantId, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for the tenant
        _featureCache.InvalidateTenant(subscription.TenantId);

        // Publish cancel event to deactivate admins
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(TenantId: subscription.TenantId, Reason: "Revoked")
            ),
            ct
        );

        // Publish event to clear permissions
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: subscription.TenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}
