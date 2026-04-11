using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>Handler for CreateEditionCommand.</summary>
public sealed class CreateEditionCommandHandler : ICommandHandler<CreateEditionCommand, string>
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
        // ── Retail Edition Gate ──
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

            // ── MaxRetailEditions Quota ──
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

        var edition = new Edition
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            DisplayNameEn = request.DisplayNameEn,
            DisplayNameAr = request.DisplayNameAr,
            Description = request.Description,
            IsSystem = false,
            IsActive = true,
            // Tenant admin creates retail edition → scope to their tenant
            CreatedByTenantId = _currentUser.ClaimTenantId,
            // ── Billing Controls ──
            AllowMonthly = request.AllowMonthly,
            AllowYearly = request.AllowYearly,
            AllowLifetime = request.AllowLifetime,
            AllowTrial = request.AllowTrial,
            TrialDurationDays = request.TrialDurationDays,
            TrialIsFree = request.TrialIsFree,
            TrialDiscountPercent = request.TrialDiscountPercent,
            GracePeriodDays = request.GracePeriodDays,
            TierLevel = request.TierLevel,
            // ── Self-Service Controls ──
            IsSelfServiceEnabled = request.IsSelfServiceEnabled,
            IsContactSalesOnly = request.IsContactSalesOnly,
        };

        // Set fallback edition if provided
        if (!string.IsNullOrEmpty(request.FallbackEditionId))
        {
            var fallbackId = _idEncryption.Decrypt(request.FallbackEditionId);
            if (fallbackId != Guid.Empty)
            {
                var fallback = await _editionRepo.GetByIdAsync(fallbackId, ct);
                if (fallback != null && !fallback.IsDeleted && !fallback.IsRetired)
                    edition.FallbackEditionId = fallbackId;
            }
        }

        // Auto-initialize ALL features with disabled/zero defaults.
        // Every edition starts with everything OFF — admin must explicitly enable what they want.
        var allFeatures = await _featureRepo.GetAllActiveAsync(ct);

        // Build a lookup of explicit overrides from request
        var overrides = new Dictionary<Guid, string>();
        if (request.Features is { Count: > 0 })
        {
            foreach (var featureReq in request.Features)
            {
                var featureId = _idEncryption.Decrypt(featureReq.FeatureId);
                if (featureId != Guid.Empty)
                    overrides[featureId] = featureReq.Value;
            }
        }

        foreach (var feature in allFeatures)
        {
            // Use the explicit override if provided, otherwise use the feature's default value
            string value;
            if (overrides.TryGetValue(feature.Id, out var overrideValue))
            {
                value = overrideValue;
            }
            else
            {
                // Use the feature's own default value from the catalog (set by FeatureSeeder)
                value = feature.DefaultValue;
            }

            // Guard: Oracle treats "" as NULL → ensure non-null value for the DB column
            if (string.IsNullOrEmpty(value))
                value = GetSafeDefault(feature.ValueType);

            edition.Features.Add(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = edition.Id,
                    FeatureId = feature.Id,
                    Value = value,
                    IsActive = true,
                }
            );
        }

        await _editionRepo.AddAsync(edition, ct);

        // ── Iron Law Validation (Child ≤ Parent) ──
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
            FeatureValueType.String => " ",
            _ => "false",
        };
}

/// <summary>Handler for UpdateEditionCommand.</summary>
public sealed class UpdateEditionCommandHandler : ICommandHandler<UpdateEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (await _editionRepo.NameExistsAsync(request.Name, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition"));

        edition.Name = request.Name;
        edition.DisplayNameEn = request.DisplayNameEn;
        edition.DisplayNameAr = request.DisplayNameAr;
        edition.Description = request.Description;

        // Parse and set overflow policy if provided
        if (!string.IsNullOrEmpty(request.OverflowPolicy))
        {
            if (
                Enum.TryParse<OverflowPolicy>(
                    request.OverflowPolicy,
                    ignoreCase: true,
                    out var policy
                )
            )
                edition.OverflowPolicy = policy;
        }

        // Set fallback edition with circular chain prevention
        if (request.FallbackEditionId != null)
        {
            if (string.IsNullOrEmpty(request.FallbackEditionId))
            {
                // Empty string = clear fallback
                edition.FallbackEditionId = null;
            }
            else
            {
                var fallbackId = _idEncryption.Decrypt(request.FallbackEditionId);
                if (fallbackId == Guid.Empty)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Invalid fallback edition ID."
                    );

                if (fallbackId == id)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "An edition cannot be its own fallback."
                    );

                // Walk the chain to prevent circular references: A→B→C→A
                var visited = new HashSet<Guid> { id };
                Guid? walkId = fallbackId;
                while (walkId.HasValue)
                {
                    if (visited.Contains(walkId.Value))
                        return Error.Validation(
                            ErrorCodes.ValidationFailed,
                            "Circular fallback chain detected."
                        );
                    visited.Add(walkId.Value);
                    var walkEdition = await _editionRepo.GetByIdAsync(walkId.Value, ct);
                    walkId = walkEdition?.FallbackEditionId;
                }

                var fallback = await _editionRepo.GetByIdAsync(fallbackId, ct);
                if (fallback == null || fallback.IsDeleted || fallback.IsRetired)
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fallback edition"));

                edition.FallbackEditionId = fallbackId;
            }
        }

        // ── Billing Controls (patch only if provided) ──
        if (request.AllowMonthly.HasValue)
            edition.AllowMonthly = request.AllowMonthly.Value;
        if (request.AllowYearly.HasValue)
            edition.AllowYearly = request.AllowYearly.Value;
        if (request.AllowLifetime.HasValue)
            edition.AllowLifetime = request.AllowLifetime.Value;
        if (request.AllowTrial.HasValue)
            edition.AllowTrial = request.AllowTrial.Value;
        if (request.TrialDurationDays.HasValue)
            edition.TrialDurationDays = request.TrialDurationDays.Value;
        if (request.TrialIsFree.HasValue)
            edition.TrialIsFree = request.TrialIsFree.Value;
        if (request.TrialDiscountPercent.HasValue)
            edition.TrialDiscountPercent = request.TrialDiscountPercent.Value;
        if (request.GracePeriodDays.HasValue)
            edition.GracePeriodDays = request.GracePeriodDays.Value;
        if (request.TierLevel.HasValue)
            edition.TierLevel = request.TierLevel.Value;
        // ── Self-Service Controls ──
        if (request.IsSelfServiceEnabled.HasValue)
            edition.IsSelfServiceEnabled = request.IsSelfServiceEnabled.Value;
        if (request.IsContactSalesOnly.HasValue)
            edition.IsContactSalesOnly = request.IsContactSalesOnly.Value;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>Handler for SetEditionFeatureCommand.</summary>
public sealed class SetEditionFeatureCommandHandler : ICommandHandler<SetEditionFeatureCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;

    public SetEditionFeatureCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
    }

    public async Task<Result> Handle(SetEditionFeatureCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);
        if (editionId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition or feature ID.");

        var editionExists = await _editionRepo.ExistsAsync(e => e.Id == editionId, ct);
        if (!editionExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var featureExists = await _featureRepo.ExistsAsync(f => f.Id == featureId, ct);
        if (!featureExists)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));

        await _editionRepo.UpsertFeatureValueAsync(editionId, featureId, request.Value, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for all tenants on this edition
        _featureCache.InvalidateAll();

        return Result.Success();
    }
}

/// <summary>Handler for DeleteEditionCommand.</summary>
public sealed class DeleteEditionCommandHandler : ICommandHandler<DeleteEditionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;

    public DeleteEditionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _subscriptionRepo = subscriptionRepo;
    }

    public async Task<Result> Handle(DeleteEditionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetByIdAsync(id, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // B3: Block deletion if there are active subscriptions on this edition
        var activeSubs = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(id, ct);
        if (activeSubs.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Cannot delete this edition — {activeSubs.Count} active subscription(s) are still using it. Cancel or migrate them first."
            );

        // Check if this edition is referenced as a fallback by another edition
        var isReferencedAsFallback = await _editionRepo.ExistsAsync(
            e => e.FallbackEditionId == id && !e.IsDeleted,
            ct
        );
        if (isReferencedAsFallback)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot delete this edition — it is referenced as a fallback plan by another edition. Remove the fallback reference first."
            );

        edition.IsDeleted = true;
        edition.DeletedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
