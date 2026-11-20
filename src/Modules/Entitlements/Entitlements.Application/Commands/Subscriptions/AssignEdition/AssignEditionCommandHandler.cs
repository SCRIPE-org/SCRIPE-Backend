// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

namespace Entitlements.Application.Commands.Subscriptions.AssignEdition;

/// <summary>Handler for AssignEditionCommand â€ creates a base subscription.</summary>
/// <summary>
/// Represents the AssignEditionCommandHandler type.
/// </summary>
public sealed class AssignEditionCommandHandler
    : IRequestHandler<AssignEditionCommand, Result<string>>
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
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly ICurrencyExchangeService _currencyExchange;
    private readonly IEmailQueue _emailQueue;
    private readonly ITenantAdminEmailResolver _contactResolver;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<AssignEditionCommandHandler> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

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
        ISubscriptionPricingService pricingService,
        IEditionPromotionRepository promoRepo,
        ICurrencyExchangeService currencyExchange,
        IEmailQueue emailQueue,
        ITenantAdminEmailResolver contactResolver,
        ITenantUrlResolver urlResolver,
        ILogger<AssignEditionCommandHandler> logger,
        ITenantInfoResolver? tenantInfoResolver = null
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
        _pricingService = pricingService;
        _promoRepo = promoRepo;
        _currencyExchange = currencyExchange;
        _emailQueue = emailQueue;
        _contactResolver = contactResolver;
        _urlResolver = urlResolver;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<string>> Handle(AssignEditionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);

        if (
            decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or edition ID.");
        var tenantId = decryptedTenantId.Value;
        var editionId = decryptedEditionId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        Guid subscriptionId = Guid.NewGuid();
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var keyBytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(
                    $"{tenantId:N}:subscriptions.assign:{request.IdempotencyKey.Trim()}"
                )
            );
            subscriptionId = new Guid(keyBytes.AsSpan(0, 16));
            var existingById = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
            if (existingById is not null && existingById.TenantId == tenantId)
            {
                if (
                    existingById.IsDeleted
                    || existingById.EditionId != editionId
                    || (request.Type.HasValue && existingById.Type != request.Type.Value)
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay(_idEncryption.Encrypt(existingById.Id));
            }
        }

        // Validate edition exists and is not retired
        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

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
            var activeForEdition = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(
                editionId,
                ct
            );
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
        bool hasNegotiatedPrice =
            request.NegotiatedAmount.HasValue && request.NegotiatedAmount.Value > 0;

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
            if (
                Enum.TryParse<Currency>(
                    negotiatedCurrencyStr,
                    ignoreCase: true,
                    out var parsedCurrency
                )
            )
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
            finalTotalAmountUsd =
                pricing.TotalAmountUsd - (promoDiscount * pricing.ExchangeRateToUsd);
            finalExchangeRate = pricing.ExchangeRateToUsd;
        }

        var subscription = new TenantSubscription
        {
            Id = subscriptionId,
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
                : (finalTotalAmount > 0 && !request.SkipPayment) ? SubscriptionStatus.PendingPayment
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

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception) when (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var raced = await _subscriptionRepo.GetByIdAsync(subscriptionId, ct);
            if (raced is not null && !raced.IsDeleted && raced.TenantId == tenantId)
            {
                if (
                    raced.EditionId != editionId
                    || (request.Type.HasValue && raced.Type != request.Type.Value)
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "An idempotency key collision with mismatched payload was detected."
                    );
                }

                return Result.Replay(_idEncryption.Encrypt(raced.Id));
            }

            throw;
        }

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

            // VEN-01B: quota provisioning removed from this handler. It now rides the
            // SubscriptionChangedEvent published above, handled by SubscriptionQuotaProvisioningHandler,
            // so every lifecycle path provisions instead of only the five that remembered to call it.
        }
        else
        {
            // PendingPayment â€ permissions will be granted after webhook confirms payment
        }

        // ── IMMEDIATE TRIAL ACTIVATION EMAIL ──
        // Send a rich "Trial Activated" email to the tenant's protected admin immediately,
        // so they don't wait up to 17 hours for the TrialNotificationJob background job.
        if (subscription.Type == SubscriptionType.Trial)
        {
            // Queued rather than awaited-inline-to-SMTP: QueueEmailAsync only enqueues (fast),
            // so this doesn't block the response, and — unlike a bare detached Task — the send
            // itself survives past this request's DI scope: Hangfire persists the job to the
            // database, and the in-process fallback runs it on a hosted worker.
            await SendTrialActivationEmailAsync(tenantId, edition, subscription, ct);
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
    /// Sends a trial activation email to the tenant's protected admin. Queued via
    /// <see cref="IEmailQueue"/> rather than sent inline: queueing is fast, so it doesn't
    /// delay the command response, and (unlike a detached fire-and-forget Task) the actual
    /// send is not tied to this request's lifetime.
    /// </summary>
    private async Task SendTrialActivationEmailAsync(
        Guid tenantId,
        Edition edition,
        TenantSubscription subscription,
        CancellationToken ct
    )
    {
        try
        {
            var contact = await _contactResolver.ResolveAsync(tenantId, ct);
            if (contact == null)
                return;

            var editionName = edition.DisplayNameEn ?? edition.Name;
            var trialEndDate = subscription.TrialEndsAt ?? subscription.EndDate;
            var daysRemaining = trialEndDate.HasValue
                ? (int)(trialEndDate.Value - DateTime.UtcNow).TotalDays
                : 14;

            // Direction for the recipient's email is resolved from the acting request's
            // locale — the same signal _l already uses for every other string in this
            // handler — rather than the hardcoded lang="en"/no-dir the old builder shipped.
            var rtl = string.Equals(_l.CurrentLanguage, "ar", StringComparison.OrdinalIgnoreCase);

            var dashboardUrl = await _urlResolver.GetTenantUrlAsync(
                tenantId,
                contact.TenantCode,
                "dashboard",
                ct
            );
            var logoUrl = ScripeEmailTheme.LogoUrl(_urlResolver.GetPlatformUrl(""));

            var subject = $"Your {daysRemaining}-Day Free Trial of {editionName} Has Started!";
            var body = BuildTrialActivationEmail(
                contact.DisplayName,
                contact.TenantName,
                editionName,
                daysRemaining,
                trialEndDate?.ToString("MMMM d, yyyy") ?? "N/A",
                dashboardUrl,
                logoUrl,
                rtl
            );

            await _emailQueue.QueueEmailAsync(
                new EmailMessage(
                    To: contact.Email,
                    Subject: subject,
                    Body: body,
                    SenderRole: EmailSenderRole.Billing
                ),
                ct
            );

            _logger.LogInformation(
                "Queued immediate trial activation email for tenant {TenantId} (Days: {Days})",
                tenantId,
                daysRemaining
            );
        }
        catch (Exception ex)
        {
            // Email failure must NOT break the subscription flow
            _logger.LogWarning(
                ex,
                "Failed to queue trial activation email for tenant {TenantId}",
                tenantId
            );
        }
    }

    /// <summary>
    /// Builds the trial activation email on the shared SCRIPE theme primitives.
    /// </summary>
    private static string BuildTrialActivationEmail(
        string adminName,
        string tenantName,
        string editionName,
        int daysRemaining,
        string trialEndDate,
        string dashboardUrl,
        string? logoUrl,
        bool rtl
    )
    {
        var safeAdminName = H(adminName);
        var safeTenantName = H(tenantName);
        var safeEditionName = H(editionName);
        var durationLabel = $"{daysRemaining} days";

        var content = string.Concat(
            P($"Hi {Strong(safeAdminName)},", rtl),
            P(
                $"Your {Strong(safeEditionName)} trial for {Strong(safeTenantName)} is now active. You have full access to all premium features for the next {Strong(durationLabel)}.",
                rtl
            ),
            Callout(
                $"🎉 Full access to every {Strong(safeEditionName)} feature is unlocked right now — no credit card required.",
                EmailTone.Success,
                rtl
            ),
            Card(
                Rows(
                    Row("Plan", safeEditionName, rtl: rtl),
                    Row("Organization", safeTenantName, rtl: rtl),
                    Row("Trial Duration", durationLabel, rtl: rtl),
                    Row("Expires On", trialEndDate, rtl: rtl, isLast: true)
                ),
                "Trial details",
                rtl
            ),
            Steps(
                rtl,
                (
                    "Full access",
                    $"Every {safeEditionName} feature is unlocked for the length of your trial."
                ),
                (
                    "No credit card required",
                    "Nothing is charged automatically when the trial ends."
                ),
                ("Seamless upgrade", "Move to a paid plan anytime without losing your setup."),
                (
                    "Data preserved",
                    "Everything you configure during the trial stays intact after it ends."
                )
            ),
            Button(dashboardUrl, "Go to Dashboard", EmailTone.Success, rtl),
            Muted("Questions? Reply to this email — our team is here to help.", rtl)
        );

        return Page(
            "Your Trial Has Started!",
            $"{durationLabel} of full access to {safeEditionName}",
            content,
            logoUrl,
            rtl: rtl,
            preheader: $"Your {safeEditionName} trial is active for {durationLabel}."
        );
    }
}
