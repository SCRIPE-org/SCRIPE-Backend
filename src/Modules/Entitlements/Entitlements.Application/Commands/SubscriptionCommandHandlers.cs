using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;

namespace Entitlements.Application.Commands;

/// <summary>Handler for AssignEditionCommand — creates a base subscription.</summary>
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

    public AssignEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ITenantHierarchyService hierarchyService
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

        var subscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = editionId,
            Type = request.Type,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            EndDate = request.EndDate,
            IsActive = true,
        };

        await _subscriptionRepo.AddAsync(subscription, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for this tenant
        _featureCache.InvalidateTenant(tenantId);

        // Auto-populate tenant permissions based on edition
        // We publish an event and let Identity module handle it to decouple the logic
        var effectiveFeatures = await GetEffectiveFeaturesAsync(edition, ct);
        var bundleExpansions = await BundleExpansionHelper.ExpandBundlesAsync(
            _editionRepo,
            editionId,
            ct
        );

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: editionId,
                    EditionName: edition.Name,
                    EndDate: request.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    BundleExpansions: bundleExpansions
                )
            ),
            ct
        );

        return _idEncryption.Encrypt(subscription.Id);
    }

    private async Task<Dictionary<string, string>> GetEffectiveFeaturesAsync(
        Edition edition,
        CancellationToken ct = default
    )
    {
        // For base assignment, the effective features are exactly the edition's features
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
}

/// <summary>Handler for ChangeEditionCommand — swaps the base edition.</summary>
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

    public ChangeEditionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionConstraintValidator constraintValidator,
        ITenantHierarchyService hierarchyService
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

        // Child <= Parent Constraint Logic
        var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(tenantId, ct);
        var constraintResult = await _constraintValidator.ValidateEditionAssignmentAsync(
            parentTenantId,
            newEditionId,
            ct
        );
        if (constraintResult.IsFailure)
            return constraintResult.Error;

        // Find current base subscription
        var currentBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (currentBase == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Tenant has no active subscription. Use the assign endpoint first."
            );

        if (currentBase.EditionId == newEditionId)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Tenant is already on this edition."
            );

        // Cancel old subscription and create new one
        var trackedOld = await _subscriptionRepo.GetByIdAsync(currentBase.Id, ct);
        if (trackedOld != null)
        {
            trackedOld.Status = SubscriptionStatus.Canceled;
            trackedOld.EndDate = DateTime.UtcNow;
        }

        var newSubscription = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = newEditionId,
            Type = SubscriptionType.Lifetime, // Or we could take this from request if added later
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            IsActive = true,
        };

        await _subscriptionRepo.AddAsync(newSubscription, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache
        _featureCache.InvalidateTenant(tenantId);

        // Publish event to sync permissions
        var newEditionWithFeatures = await _editionRepo.GetWithFeaturesAsync(newEdition.Id, ct);
        var editionFeatures = newEditionWithFeatures?.Features ?? new List<EditionFeature>();
        var effectiveFeatures = new Dictionary<string, string>();
        foreach (var ef in editionFeatures)
        {
            if (!string.IsNullOrEmpty(ef.Feature?.Name))
                effectiveFeatures[ef.Feature.Name] = ef.Value;
        }

        var bundleExpansions = await BundleExpansionHelper.ExpandBundlesAsync(
            _editionRepo,
            newEdition.Id,
            ct
        );

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: newEdition.Id,
                    EditionName: newEdition.Name,
                    EndDate: newSubscription.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    BundleExpansions: bundleExpansions
                )
            ),
            ct
        );

        return Result.Success();
    }
}

/// <summary>Handler for RevokeSubscriptionCommand — cancels a subscription.</summary>
public sealed class RevokeSubscriptionCommandHandler : ICommandHandler<RevokeSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;

    public RevokeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
    }

    public async Task<Result> Handle(RevokeSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.SubscriptionId);
        if (id == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Subscription is already canceled."
            );

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.EndDate = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for the tenant
        _featureCache.InvalidateTenant(subscription.TenantId);

        // Publish event to clear permissions (no bundles during revoke)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: subscription.TenantId,
                    EditionId: null, // No active edition
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(), // No features
                    BundleExpansions: null // No bundles on revoke
                )
            ),
            ct
        );

        return Result.Success();
    }
}

// ── Shared Bundle Expansion Helper ──

file static class BundleExpansionHelper
{
    /// <summary>
    /// Load an edition's bundles and expand them into BundleExpansionDto list.
    /// Returns null if no bundles are attached.
    /// </summary>
    public static async Task<List<BundleExpansionDto>?> ExpandBundlesAsync(
        IEditionRepository editionRepo,
        Guid editionId,
        CancellationToken ct
    )
    {
        var editionWithBundles = await editionRepo.GetWithBundlesAsync(editionId, ct);
        if (editionWithBundles?.Bundles == null || editionWithBundles.Bundles.Count == 0)
            return null;

        var expansions = new List<BundleExpansionDto>();

        foreach (var eb in editionWithBundles.Bundles)
        {
            var bundle = eb.Bundle;
            if (bundle == null || bundle.IsDeleted || bundle.IsRetired)
                continue;

            var grantCodes = bundle
                .PermissionRules.Where(r => r.Mode == "grant" && !r.IsDeleted)
                .Select(r => r.PermissionCode)
                .ToList();

            var denyCodes = bundle
                .PermissionRules.Where(r => r.Mode == "deny" && !r.IsDeleted)
                .Select(r => r.PermissionCode)
                .ToList();

            var featureOverrides = bundle
                .FeatureRules.Where(r => !r.IsDeleted)
                .ToDictionary(r => r.FeatureName, r => r.Value);

            expansions.Add(
                new BundleExpansionDto(
                    BundleName: bundle.Name,
                    GrantPermissionCodes: grantCodes,
                    DenyPermissionCodes: denyCodes,
                    FeatureOverrides: featureOverrides
                )
            );
        }

        return expansions.Count > 0 ? expansions : null;
    }
}
