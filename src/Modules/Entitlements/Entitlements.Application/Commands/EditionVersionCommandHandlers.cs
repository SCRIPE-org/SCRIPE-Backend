using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;

/// <summary>Handler for CreateEditionVersionCommand — creates a draft version with feature snapshot.</summary>
public sealed class CreateEditionVersionCommandHandler
    : ICommandHandler<CreateEditionVersionCommand, string>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateEditionVersionCommandHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(
        CreateEditionVersionCommand request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // Build feature snapshot: featureId (raw GUID) → value
        Dictionary<string, string> featureSnapshot;

        if (request.FeatureValues != null && request.FeatureValues.Count > 0)
        {
            // Frontend sends featureName → value. We resolve to featureId → value
            // using the edition's current feature list (which has Feature nav loaded).
            var nameToId = edition
                .Features.Where(f => !f.IsDeleted && f.Feature != null)
                .ToDictionary(f => f.Feature.Name, f => f.FeatureId);

            featureSnapshot = new Dictionary<string, string>();
            foreach (var (featureName, value) in request.FeatureValues)
            {
                if (nameToId.TryGetValue(featureName, out var featureId))
                {
                    featureSnapshot[featureId.ToString()] = value;
                }
            }
        }
        else
        {
            // Fallback: snapshot current edition features (backward compat)
            featureSnapshot = edition
                .Features.Where(f => !f.IsDeleted)
                .ToDictionary(f => f.FeatureId.ToString(), f => f.Value);
        }

        var snapshotJson = JsonSerializer.Serialize(featureSnapshot);

        // Determine next version number
        var nextVersion = edition.CurrentVersion + 1;

        var version = new EditionVersion
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            VersionNumber = nextVersion,
            ChangeNotes = request.ChangeNotes,
            RolloutStrategy = RolloutStrategy.Immediate,
            Status = RolloutStatus.Draft,
            FeatureValuesJson = snapshotJson,
            // ── Pricing Snapshot (Stripe-style immutable price versioning) ──
            PricingSnapshotJson =
                request.PricingSnapshot != null && request.PricingSnapshot.Count > 0
                    ? JsonSerializer.Serialize(request.PricingSnapshot)
                    : null,
            PublishedBy = _currentUser.Id,
        };

        await _editionRepo.AddVersionAsync(version, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(version.Id);
    }
}

/// <summary>Handler for PublishEditionVersionCommand — starts rollout.</summary>
public sealed class PublishEditionVersionCommandHandler
    : ICommandHandler<PublishEditionVersionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<PublishEditionVersionCommandHandler> _logger;

    public PublishEditionVersionCommandHandler(
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        IEditionPriceRepository priceRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<PublishEditionVersionCommandHandler> logger
    )
    {
        _editionRepo = editionRepo;
        _subscriptionRepo = subscriptionRepo;
        _priceRepo = priceRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(PublishEditionVersionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var versionId = _idEncryption.Decrypt(request.VersionId);
        if (editionId == Guid.Empty || versionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var version = edition.Versions.FirstOrDefault(v => v.Id == versionId && !v.IsDeleted);
        if (version == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition version"));

        if (version.Status != RolloutStatus.Draft)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only draft versions can be published."
            );

        // Parse rollout strategy
        if (
            !Enum.TryParse<RolloutStrategy>(
                request.RolloutStrategy,
                ignoreCase: true,
                out var strategy
            )
        )
            return Error.Validation(ErrorCodes.ValidationFailed, "Invalid rollout strategy.");

        version.RolloutStrategy = strategy;
        version.ScheduledAt = request.ScheduledAt;
        version.CanaryPercentage = request.CanaryPercentage;

        switch (strategy)
        {
            case RolloutStrategy.Immediate:
                ApplyVersionToEdition(edition, version);
                await ApplyPricingSnapshotAsync(edition.Id, version, ct);
                version.Status = RolloutStatus.Completed;
                version.CompletedAt = DateTime.UtcNow;
                edition.CurrentVersion = version.VersionNumber;
                break;

            case RolloutStrategy.Scheduled:
                if (!request.ScheduledAt.HasValue)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Scheduled rollout requires a date."
                    );
                version.Status = RolloutStatus.Pending;
                break;

            case RolloutStrategy.AtRenewal:
                version.Status = RolloutStatus.Pending;
                break;

            case RolloutStrategy.Staged:
                if (
                    !request.CanaryPercentage.HasValue
                    || request.CanaryPercentage < 1
                    || request.CanaryPercentage > 99
                )
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Staged rollout requires a canary percentage (1-99)."
                    );
                version.Status = RolloutStatus.Rolling;
                break;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // If strategy was immediate, sync all tenants on this edition
        if (strategy == RolloutStrategy.Immediate)
        {
            await SyncTenantsOnEditionAsync(edition, ct);
        }

        _logger.LogInformation(
            "Edition version {VersionNumber} published for edition {EditionId} with strategy {Strategy}",
            version.VersionNumber,
            editionId,
            strategy
        );

        return Result.Success();
    }

    private void ApplyVersionToEdition(Edition edition, EditionVersion version)
    {
        var snapshot =
            JsonSerializer.Deserialize<Dictionary<string, string>>(version.FeatureValuesJson)
            ?? new Dictionary<string, string>();

        foreach (var (featureIdStr, value) in snapshot)
        {
            if (!Guid.TryParse(featureIdStr, out var featureId))
                continue;

            var existingFeature = edition.Features.FirstOrDefault(f =>
                f.FeatureId == featureId && !f.IsDeleted
            );

            if (existingFeature != null)
            {
                existingFeature.Value = value;
            }
            else
            {
                edition.Features.Add(
                    new EditionFeature
                    {
                        Id = Guid.NewGuid(),
                        EditionId = edition.Id,
                        FeatureId = featureId,
                        Value = value,
                        IsActive = true,
                    }
                );
            }
        }
    }

    /// <summary>
    /// If the version includes a pricing snapshot, replace the edition's current prices.
    /// Existing active subscriptions are grandfathered (their BaseAmount is already locked on the TenantSubscription entity).
    /// </summary>
    private async Task ApplyPricingSnapshotAsync(
        Guid editionId,
        EditionVersion version,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(version.PricingSnapshotJson))
            return;

        var pricingItems = JsonSerializer.Deserialize<List<PricingSnapshotItem>>(
            version.PricingSnapshotJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        if (pricingItems == null || pricingItems.Count == 0)
            return;

        // Delete existing prices for this edition (they are replaced by the new version's pricing)
        await _priceRepo.DeleteByEditionAsync(editionId, ct);

        // Create new prices from the snapshot
        foreach (var item in pricingItems)
        {
            if (
                !Enum.TryParse<Core.Domain.Enums.Currency>(
                    item.Currency,
                    ignoreCase: true,
                    out var currency
                )
            )
                continue;
            if (!Enum.TryParse<BillingCycle>(item.BillingCycle, ignoreCase: true, out var cycle))
                continue;

            await _priceRepo.UpsertAsync(
                new EditionPrice
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    Currency = currency,
                    BillingCycle = cycle,
                    Amount = item.Amount,
                },
                ct
            );
        }

        _logger.LogInformation(
            "Applied pricing snapshot ({Count} prices) from version {VersionNumber} for edition {EditionId}",
            pricingItems.Count,
            version.VersionNumber,
            editionId
        );
    }

    private async Task SyncTenantsOnEditionAsync(Edition edition, CancellationToken ct)
    {
        var activeSubscriptions = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(
            edition.Id,
            ct
        );

        if (activeSubscriptions.Count == 0)
            return;

        var effectiveFeatures = new Dictionary<string, string>();
        foreach (var ef in edition.Features.Where(f => !f.IsDeleted))
        {
            if (!string.IsNullOrEmpty(ef.Feature?.Name))
                effectiveFeatures[ef.Feature.Name] = ef.Value;
        }

        foreach (var sub in activeSubscriptions)
        {
            _featureCache.InvalidateTenant(sub.TenantId);

            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: sub.TenantId,
                        EditionId: edition.Id,
                        EditionName: edition.Name,
                        EndDate: sub.EndDate,
                        EffectiveFeatures: effectiveFeatures,
                        AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                        BundleExpansions: null
                    )
                ),
                ct
            );
        }

        _logger.LogInformation(
            "Synced {Count} tenants after edition version rollout for edition {EditionId}",
            activeSubscriptions.Count,
            edition.Id
        );
    }
}

/// <summary>Handler for CancelEditionVersionCommand.</summary>
public sealed class CancelEditionVersionCommandHandler
    : ICommandHandler<CancelEditionVersionCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CancelEditionVersionCommandHandler(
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

    public async Task<Result> Handle(CancelEditionVersionCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        var versionId = _idEncryption.Decrypt(request.VersionId);
        if (editionId == Guid.Empty || versionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var version = edition.Versions.FirstOrDefault(v => v.Id == versionId && !v.IsDeleted);
        if (version == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition version"));

        if (version.Status == RolloutStatus.Completed)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot cancel a completed rollout."
            );

        if (version.Status == RolloutStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "This version is already canceled."
            );

        version.Status = RolloutStatus.Canceled;
        version.CanceledAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for DirectApplyEditionFeaturesCommand — applies feature changes immediately
/// without versioning, then syncs all affected tenants.
/// </summary>
public sealed class DirectApplyEditionFeaturesCommandHandler
    : ICommandHandler<DirectApplyEditionFeaturesCommand>
{
    private readonly IEditionRepository _editionRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<DirectApplyEditionFeaturesCommandHandler> _logger;

    public DirectApplyEditionFeaturesCommandHandler(
        IEditionRepository editionRepo,
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<DirectApplyEditionFeaturesCommandHandler> logger
    )
    {
        _editionRepo = editionRepo;
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(
        DirectApplyEditionFeaturesCommand request,
        CancellationToken ct
    )
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // Resolve featureName → featureId from loaded features
        var nameToFeature = edition
            .Features.Where(f => !f.IsDeleted && f.Feature != null)
            .ToDictionary(f => f.Feature.Name, f => f);

        // Apply each feature change
        foreach (var (featureName, value) in request.FeatureValues)
        {
            if (nameToFeature.TryGetValue(featureName, out var ef))
            {
                ef.Value = value;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Sync all tenants on this edition
        var activeSubscriptions = await _subscriptionRepo.GetActiveSubscriptionsByEditionAsync(
            editionId,
            ct
        );

        if (activeSubscriptions.Count > 0)
        {
            // Build effective features from updated edition
            var effectiveFeatures = new Dictionary<string, string>();
            foreach (var ef in edition.Features.Where(f => !f.IsDeleted))
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }

            foreach (var sub in activeSubscriptions)
            {
                _featureCache.InvalidateTenant(sub.TenantId);

                await _publisher.Publish(
                    new DomainEventNotification<SubscriptionChangedEvent>(
                        new SubscriptionChangedEvent(
                            TenantId: sub.TenantId,
                            EditionId: editionId,
                            EditionName: edition.Name,
                            EndDate: sub.EndDate,
                            EffectiveFeatures: effectiveFeatures,
                            AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                            BundleExpansions: null
                        )
                    ),
                    ct
                );
            }

            _logger.LogInformation(
                "Direct-applied features to edition {EditionId} and synced {Count} tenants",
                editionId,
                activeSubscriptions.Count
            );
        }

        return Result.Success();
    }
}
