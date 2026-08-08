// FILE-EXCEPTION: file length
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.AssignEdition;

/// <summary>Handler for AssignEditionCommand â€ creates a base subscription.</summary>
public sealed class AssignEditionCommandHandler : IRequestHandler<AssignEditionCommand, Result<string>>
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
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);

        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty ||
            decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");
        var tenantId = decryptedTenantId.Value;
        var editionId = decryptedEditionId.Value;

        // Validate edition exists and is not retired
        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsRetired)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot assign a retired edition."
            );

        // ── Auto-resolve subscription type from edition if not explicitly set ──
        // When no type is sent (null), pick the first type the edition permits,
        // in priority order: Free-edition → Trial → Monthly → Yearly → Lifetime
        SubscriptionType? resolvedType = request.Type;
        if (resolvedType == null)
        {
            // Contact-Sales editions never auto-resolve: they carry no enabled billing
            // type by design and require an admin-negotiated price. Callers MUST pass
            // an explicit Type (and normally a NegotiatedAmount) — never leave this to
            // auto-resolution. Fail with a specific message instead of falling through
            // to the generic "no allowed subscription types" case below.
            if (edition.IsContactSalesOnly)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "This edition requires Contact Sales: an explicit subscription type and negotiated price must be provided. It cannot be auto-assigned."
                );

            if (edition.IsFree)
                resolvedType = SubscriptionType.Free; // Free = permanent $0 subscription
            else if (edition.AllowTrial)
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
        var finalType = resolvedType.Value;

        // ── Billing Type Validation (per-edition controls) ──
        // Skip for free editions — they don't use billing type controls
        if (!edition.IsFree)
        {
            var billingTypeError = SubscriptionDateHelper.ValidateBillingTypeAllowed(
                edition,
                finalType
            );
            if (billingTypeError != null)
                return billingTypeError;
        }

        // ── E-09: MaxActiveSubscriptions quota check ──
        // -1 = unlimited, 0 = blocked, N = limit
        if (edition.MaxActiveSubscriptions >= 0)
        {
            var activeForEdition = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(editionId, ct);
            if (activeForEdition.Count >= edition.MaxActiveSubscriptions)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"This edition has reached its maximum active subscription limit ({edition.MaxActiveSubscriptions})."
                );
        }

        // Ã¢â€â‚¬Ã¢â€â‚¬ Trial-once-per-edition validation Ã¢â€â‚¬Ã¢â€â‚¬
        if (finalType == SubscriptionType.Trial)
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

        // Ã¢â€â‚¬Ã¢â€â‚¬ AUTO-CALCULATE EndDate from Type Ã¢â€â‚¬Ã¢â€â‚¬
        var calculatedEndDate = SubscriptionDateHelper.CalculateEndDate(
            finalType,
            request.EndDate,
            edition.TrialDurationDays
        );

        // Ã¢â€â‚¬Ã¢â€â‚¬ CALCULATE PRICING Ã¢â€â‚¬Ã¢â€â‚¬
        var pricing = await _pricingService.CalculateAsync(
            editionId,
            request.Currency,
            finalType,
            tenantId,
            ct
        );

        // Ã¢â€â‚¬Ã¢â€â‚¬ APPLY PROMOTION (by ID or by PromoCode) Ã¢â€â‚¬Ã¢â€â‚¬
        Guid? appliedPromoId = null;
        string? appliedPromotionName = null;
        decimal promoDiscount = 0;

        EditionPromotion? promo = null;

        // Path 1: PromotionId provided (auto-applied from dropdown)
        if (!string.IsNullOrWhiteSpace(request.PromotionId))
        {
            var decryptedPromoId = _idEncryption.TryDecrypt(request.PromotionId);
            if (decryptedPromoId is not null && decryptedPromoId != Guid.Empty)
                promo = await _promoRepo.GetByIdAsync(decryptedPromoId.Value, ct);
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
                var subBillingCycle = finalType switch
                {
                    SubscriptionType.Monthly => BillingCycle.Monthly,
                    SubscriptionType.Yearly => BillingCycle.Yearly,
                    SubscriptionType.Lifetime => BillingCycle.Lifetime,
                    SubscriptionType.Free => BillingCycle.Lifetime,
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
            else // FixedAmount â€ convert from promo currency to subscription currency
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

        // ── RESOLVE PRICING (catalog or admin-negotiated) ──────────────────────────
        // If admin set a custom deal price → bypass catalog pricing entirely.
        bool hasNegotiatedPrice = request.NegotiatedAmount.HasValue && request.NegotiatedAmount.Value > 0;

        decimal finalBaseAmount;
        decimal finalTotalAmount;
        decimal finalTotalAmountUsd;
        decimal finalExchangeRate;
        Currency finalCurrency = pricing.Currency;

        if (hasNegotiatedPrice)
        {
            // Admin-negotiated enterprise deal — override catalog pricing
            // NegotiatedCurrency takes priority; falls back to standard Currency field
            var negotiatedCurrencyStr = request.NegotiatedCurrency ?? request.Currency.ToString();
            if (Enum.TryParse<Currency>(negotiatedCurrencyStr, ignoreCase: true, out var parsedCurrency))
                finalCurrency = parsedCurrency;

            finalBaseAmount = request.NegotiatedAmount!.Value;
            finalTotalAmount = request.NegotiatedAmount.Value;
            finalExchangeRate = pricing.ExchangeRateToUsd; // best available rate for USD normalization
            finalTotalAmountUsd = Math.Round(finalTotalAmount * finalExchangeRate, 2);
        }
        else
        {
            // Standard catalog pricing
            finalBaseAmount = pricing.BaseAmount;
            finalTotalAmount = pricing.TotalAmount - promoDiscount;
            finalTotalAmountUsd = pricing.TotalAmountUsd - (promoDiscount * pricing.ExchangeRateToUsd);
            finalExchangeRate = pricing.ExchangeRateToUsd;
        }

        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = editionId,
            Type = finalType,
            // ── GAP-03: Payment-gated subscription status ──
            // Trial          → Trialing (no payment needed)
            // Paid + SkipPayment OR NegotiatedPrice → Active (admin override / deal billing)
            // Paid + pricing > 0 → PendingPayment (requires checkout completion)
            // Paid + pricing = 0 (free edition) → Active
            Status =
                finalType == SubscriptionType.Trial ? SubscriptionStatus.Trialing
                : (finalTotalAmount > 0 && !request.SkipPayment)
                    ? SubscriptionStatus.PendingPayment
                : SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            EndDate = calculatedEndDate,
            TrialEndsAt = finalType == SubscriptionType.Trial ? calculatedEndDate : null,
            GracePeriodEndsAt =
                calculatedEndDate.HasValue && edition.GracePeriodDays > 0
                    ? calculatedEndDate.Value.AddDays(edition.GracePeriodDays)
                    : null,
            // Active when: trial, free, skip-payment
            IsActive =
                (finalType == SubscriptionType.Trial)
                || (finalTotalAmount <= 0)
                || request.SkipPayment,
            ExpiryBehavior = request.ExpiryBehavior,
            // ── Pricing fields ──
            Currency = finalCurrency,
            BaseAmount = finalBaseAmount,
            AdjustmentAmount = hasNegotiatedPrice ? 0 : pricing.AdjustmentAmount,
            TotalAmount = finalTotalAmount,
            TotalAmountUsd = finalTotalAmountUsd,
            ExchangeRateToUsd = finalExchangeRate,
            // ── Custom negotiated price stamp ──
            IsCustomPrice = hasNegotiatedPrice,
            NegotiatedAmount = hasNegotiatedPrice ? request.NegotiatedAmount : null,
            // ── Promotion tracking ──
            AppliedPromotionId = appliedPromoId,
            AppliedPromoCode = promo?.PromoCode,
            AppliedPromotionName = appliedPromotionName,
            PromotionDiscount = hasNegotiatedPrice ? 0 : promoDiscount,
            PromotionExpiresAt =
                !hasNegotiatedPrice && promo != null && promo.DurationDays > 0
                    ? DateTime.UtcNow.AddDays(promo.DurationDays)
                    : null,
        };

        await _subscriptionRepo.AddAsync(subscription, ct);

        // Capture trial snapshot for overflow detection on trial expiry
        if (finalType == SubscriptionType.Trial)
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

        // Ã¢â€â‚¬Ã¢â€â‚¬ GAP-A Fix: Only sync permissions for ACTIVE / TRIALING subscriptions Ã¢â€â‚¬Ã¢â€â‚¬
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
            // PendingPayment â€ permissions will be granted after webhook confirms payment
        }

        // â”€â”€ IMMEDIATE TRIAL ACTIVATION EMAIL â”€â”€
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

            await _emailSender.ForRole(EmailSenderRole.Billing).SendEmailAsync(contact.Email, subject, body);

            _logger.LogInformation(
                "Sent immediate trial activation email for tenant {TenantId} (Days: {Days})",
                tenantId,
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
                    Questions? Reply to this email â€” our team is here to help.
                  </p>
                </div>
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">SCRIPE Platform</p>
                </div>
              </div>
            </body>
            </html>
            """;
    }
}
