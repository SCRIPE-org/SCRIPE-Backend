using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.CreateEdition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Editions.CreateEdition;

/// <summary>Handler for CreateEditionCommand.</summary>
/// <summary>
/// Represents the CreateEditionCommandHandler type.
/// </summary>
public sealed class CreateEditionCommandHandler
    : IRequestHandler<CreateEditionCommand, Result<string>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILocalizer _l;
    private readonly IEditionConstraintValidator _constraintValidator;
    private readonly ISubscriptionRepository _subscriptionRepo;

    public CreateEditionCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ISubscriptionRepository subscriptionRepo
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _l = localizer;
        _constraintValidator = constraintValidator;
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result<string>> Handle(CreateEditionCommand request, CancellationToken ct)
    {
        // â”€â”€ Retail Edition Gate â”€â”€
        // When a tenant admin (non-system) creates an edition, it's a "retail" edition.
        // Check if their subscription includes the Tenancy.RetailerEditions feature.
        if (_currentUser.ClaimTenantId.HasValue)
        {
            var canRetail = await _featureChecker.IsEnabledAsync(
                _currentUser.ClaimTenantId.Value,
                "Tenancy.RetailerEditions",
                ct
            );
            if (!canRetail)
            {
                return Error.Forbidden(
                    ErrorCodes.FeatureDisabled,
                    _l["feature.retailEditionsDisabled"]
                );
            }

            // â”€â”€ MaxRetailEditions Quota â”€â”€
            // Check if the tenant has reached the maximum number of retail editions allowed.
            var maxRetailEditions = await _featureChecker.GetLimitAsync(
                _currentUser.ClaimTenantId.Value,
                "Tenancy.MaxRetailEditions",
                ct
            );
            if (maxRetailEditions != -1) // -1 = unlimited
            {
                var existingEditions = await _editionRepo.GetByCreatorTenantAsync(
                    _currentUser.ClaimTenantId.Value,
                    ct
                );
                var activeCount = existingEditions.Count(e => !e.IsDeleted);
                if (activeCount >= maxRetailEditions)
                {
                    return Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        _l[
                            "quota.maxRetailEditions",
                            new { current = activeCount, max = maxRetailEditions }
                        ]
                    );
                }
            }
        }

        if (await _editionRepo.NameExistsAsync(request.Name, null, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition"));

        // â”€â”€ Free Edition Invariants â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Resolve CategoryId from encrypted request before we apply rules.
        Guid? resolvedCategoryId = null;
        if (!string.IsNullOrEmpty(request.EditionCategoryId))
        {
            var resolvedCatId = _idEncryption.TryDecrypt(request.EditionCategoryId);
            if (resolvedCatId.HasValue && resolvedCatId != Guid.Empty)
                resolvedCategoryId = resolvedCatId;
        }

        // Detect whether the new edition is free (all billing off).
        var isFreeEdition =
            !request.AllowTrial
            && !request.AllowMonthly
            && !request.AllowYearly
            && !request.AllowLifetime;

        if (isFreeEdition && resolvedCategoryId.HasValue)
        {
            // Rule 1: Only one free edition per category.
            var existingFreeCount = await _editionRepo.CountFreeEditionsByCategoryAsync(
                resolvedCategoryId.Value,
                null,
                ct
            );
            if (existingFreeCount > 0)
                return Error.Conflict(
                    "free_edition_exists",
                    "A free edition already exists in this category. Only one free edition per category is allowed."
                );

            // Rule 2: Free tier auto-corrected to sit below the lowest paid tier.
            var minPaidTier = await _editionRepo.GetMinPaidTierLevelByCategoryAsync(
                resolvedCategoryId.Value,
                null,
                ct
            );
            if (minPaidTier.HasValue && request.TierLevel >= minPaidTier.Value)
                // Override: free edition is always forced to TierLevel = minPaidTier - 1 (minimum 0).
                request = request with
                {
                    TierLevel = Math.Max(0, minPaidTier.Value - 1),
                };
        }

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            DisplayNameEn = request.DisplayNameEn,
            DisplayNameAr = request.DisplayNameAr,
            Description = request.Description,
            Tagline = request.Tagline,
            RecommendationLabels = request.RecommendationLabels,
            IsSystem = false,
            IsActive = true,
            // Tenant admin creates retail edition â†’ scope to their tenant
            CreatedByTenantId = _currentUser.ClaimTenantId,
            // â”€â”€ Billing Controls â”€â”€
            AllowMonthly = request.AllowMonthly,
            AllowYearly = request.AllowYearly,
            AllowLifetime = request.AllowLifetime,
            AllowTrial = request.AllowTrial,
            TrialDurationDays = request.TrialDurationDays,
            TrialIsFree = request.TrialIsFree,
            TrialDiscountPercent = request.TrialDiscountPercent,
            GracePeriodDays = request.GracePeriodDays,
            MaxActiveSubscriptions = request.MaxActiveSubscriptions,
            TierLevel = request.TierLevel,
            // â”€â”€ Self-Service Controls â”€â”€
            IsSelfServiceEnabled = request.IsSelfServiceEnabled,
            IsContactSalesOnly = request.IsContactSalesOnly,
            // â”€â”€ Category â”€â”€ (reuse resolvedCategoryId computed above -- avoid decrypting twice)
            EditionCategoryId = resolvedCategoryId,
            // â”€â”€ Downgrade Policy â”€â”€
            OverflowPolicy =
                request.OverflowPolicy != null
                && Enum.TryParse<OverflowPolicy>(request.OverflowPolicy, true, out var parsedPolicy)
                    ? parsedPolicy
                    : OverflowPolicy.Block,
            // â”€â”€ Stripe Connect commission override â”€â”€
            ConnectCommissionRate = request.ConnectCommissionRate,
        };

        // Set fallback edition if provided
        if (!string.IsNullOrEmpty(request.FallbackEditionId))
        {
            var fallbackId = _idEncryption.TryDecrypt(request.FallbackEditionId);
            if (fallbackId.HasValue && fallbackId != Guid.Empty)
            {
                var fallback = await _editionRepo.GetByIdAsync(fallbackId.Value, ct);
                if (fallback != null && !fallback.IsDeleted && !fallback.IsRetired)
                    edition.FallbackEditionId = fallbackId;
            }
        }

        // Auto-initialize ALL features with disabled/zero defaults.
        // Every edition starts with everything OFF — admin must explicitly enable what they want.
        var allFeatures = await _featureRepo.GetAllActiveAsync(ct);

        // Build a lookup of explicit overrides from request (value + optional display labels)
        var overrides =
            new Dictionary<Guid, (string Value, string? DisplayLabelEn, string? DisplayLabelAr)>();
        if (request.Features is { Count: > 0 })
        {
            foreach (var featureReq in request.Features)
            {
                var featureId = _idEncryption.TryDecrypt(featureReq.FeatureId);
                if (featureId.HasValue && featureId != Guid.Empty)
                    overrides[featureId.Value] = (
                        featureReq.Value,
                        featureReq.DisplayLabelEn,
                        featureReq.DisplayLabelAr
                    );
            }
        }

        foreach (var feature in allFeatures)
        {
            // Use the explicit override if provided, otherwise use the feature's default value
            string value;
            string? displayLabelEn = null;
            string? displayLabelAr = null;
            if (overrides.TryGetValue(feature.Id, out var overrideData))
            {
                value = overrideData.Value;
                displayLabelEn = overrideData.DisplayLabelEn;
                displayLabelAr = overrideData.DisplayLabelAr;
            }
            else
            {
                // Use the feature's own default value from the catalog (set by FeatureSeeder)
                value = feature.DefaultValue;
            }

            // Guard: Oracle treats "" as NULL â†’ ensure non-null value for the DB column
            if (string.IsNullOrEmpty(value))
                value = GetSafeDefault(feature.ValueType);

            edition.Features.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = edition.Id,
                    FeatureId = feature.Id,
                    Value = value,
                    DisplayLabelEn = displayLabelEn,
                    DisplayLabelAr = displayLabelAr,
                    IsActive = true,
                }
            );
        }

        await _editionRepo.AddAsync(edition, ct);

        // â”€â”€ Iron Law Validation (Child Ã¢â€°Â¤ Parent) â”€â”€
        // For retail editions, validate that the features don't exceed the creator's own subscription.
        // We validate AFTER building the features but BEFORE saving, so we have full feature data.
        if (_currentUser.ClaimTenantId.HasValue)
        {
            var editionFeatures = edition
                .Features.Where(f =>
                    f.Feature?.Name != null || allFeatures.Any(af => af.Id == f.FeatureId)
                )
                .ToDictionary(
                    f => allFeatures.First(af => af.Id == f.FeatureId).Name,
                    f => f.Value
                );

            var constraintResult = await _constraintValidator.ValidateAgainstParentAsync(
                _currentUser.ClaimTenantId,
                editionFeatures,
                ct
            );
            if (!constraintResult.IsSuccess)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["edition.exceedsCreatorLimits"]
                );
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(edition.Id);
    }

    /// <summary>
    /// Returns a safe non-null default for each value type.
    /// Oracle treats "" as NULL, so String types get a space placeholder.
    /// </summary>
    private static string GetSafeDefault(FeatureValueType type) =>
        type switch
        {
            FeatureValueType.Boolean => "false",
            FeatureValueType.Numeric => "0",
            FeatureValueType.Text => " ",
            _ => "false",
        };
}
