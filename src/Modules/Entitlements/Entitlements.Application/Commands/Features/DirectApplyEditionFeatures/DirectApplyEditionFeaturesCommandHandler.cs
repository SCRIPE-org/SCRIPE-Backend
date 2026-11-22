using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;

/// <summary>
/// Handler for DirectApplyEditionFeaturesCommand — applies feature changes immediately
/// without versioning, then syncs all affected tenants.
/// </summary>
public sealed class DirectApplyEditionFeaturesCommandHandler
    : IRequestHandler<DirectApplyEditionFeaturesCommand, Result>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IFeatureRepository _featureRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService _hierarchyService;
    private readonly ILogger<DirectApplyEditionFeaturesCommandHandler> _logger;

    public DirectApplyEditionFeaturesCommandHandler(
        IEditionRepository editionRepo,
        IFeatureRepository featureRepo,
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ITenantHierarchyService hierarchyService,
        ILogger<DirectApplyEditionFeaturesCommandHandler> logger
    )
    {
        _editionRepo = editionRepo;
        _featureRepo = featureRepo;
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _currentUser = currentUser;
        _hierarchyService = hierarchyService;
        _logger = logger;
    }

    public async Task<Result> Handle(
        DirectApplyEditionFeaturesCommand request,
        CancellationToken ct
    )
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        if (decryptedEditionId is null || decryptedEditionId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );
        var editionId = decryptedEditionId.Value;

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

        // Resolve featureName → featureId from loaded features
        var nameToFeature = edition
            .Features.Where(f => !f.IsDeleted && f.Feature != null)
            .ToDictionary(f => f.Feature.Name, f => f);

        // GAP-E1 FIX: If any requested features are not yet assigned to this edition,
        // load active catalog features and instantiate new EditionFeature records.
        var allTargetNames = request
            .FeatureValues.Keys.Union(
                request.DisplayLabelOverrides?.Keys ?? Enumerable.Empty<string>()
            )
            .Union(request.HighlightOverrides?.Keys ?? Enumerable.Empty<string>())
            .Distinct()
            .ToList();

        var missingNames = allTargetNames.Except(nameToFeature.Keys).ToList();
        if (missingNames.Count > 0)
        {
            var activeFeatures = await _featureRepo.GetAllActiveAsync(ct);
            var featuresByName = activeFeatures.ToDictionary(f => f.Name, f => f);

            foreach (var name in missingNames)
            {
                if (featuresByName.TryGetValue(name, out var featureDef))
                {
                    var newEf = new EditionFeature
                    {
                        Id = Guid.NewGuid(),
                        EditionId = edition.Id,
                        FeatureId = featureDef.Id,
                        Feature = featureDef,
                        Value = request.FeatureValues.TryGetValue(name, out var val)
                            ? val
                            : featureDef.DefaultValue,
                        IsActive = true,
                    };
                    edition.Features.Add(newEf);
                    nameToFeature[name] = newEf;
                }
            }
        }

        // Apply each feature change
        foreach (var (featureName, value) in request.FeatureValues)
        {
            if (nameToFeature.TryGetValue(featureName, out var ef))
            {
                ef.Value = value;
            }
        }

        // Apply marketing display label overrides (if any)
        if (request.DisplayLabelOverrides != null)
        {
            foreach (var (featureName, labels) in request.DisplayLabelOverrides)
            {
                if (nameToFeature.TryGetValue(featureName, out var ef))
                {
                    ef.DisplayLabelEn = string.IsNullOrWhiteSpace(labels.En) ? null : labels.En;
                    ef.DisplayLabelAr = string.IsNullOrWhiteSpace(labels.Ar) ? null : labels.Ar;
                }
            }
        }

        // Apply highlight overrides (if any)
        if (request.HighlightOverrides != null)
        {
            foreach (var (featureName, (isHighlight, highlightOrder)) in request.HighlightOverrides)
            {
                if (nameToFeature.TryGetValue(featureName, out var ef))
                {
                    ef.IsHighlight = isHighlight;
                    ef.HighlightOrder = highlightOrder;
                }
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

                // GAP-M3 FIX: Re-provision QuotaCounter rows when features are directly applied.
                // Matches the fix in PublishEditionVersionCommandHandler (GAP-M2).
                try
                {
                    var parentTenantId = await _hierarchyService.GetParentTenantIdAsync(
                        sub.TenantId,
                        ct
                    );
                    // VEN-01B: quota provisioning removed from this handler. It now rides the
                    // SubscriptionChangedEvent published above, handled by SubscriptionQuotaProvisioningHandler,
                    // so every lifecycle path provisions instead of only the five that remembered to call it.
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "GAP-M3: Failed to re-provision quota counters for tenant {TenantId} after direct feature apply.",
                        sub.TenantId
                    );
                    // Non-fatal: permissions will be correct; quotas may lag until next reconciliation.
                }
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
