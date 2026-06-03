using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;


/// <summary>
/// Handler for DirectApplyEditionFeaturesCommand — applies feature changes immediately
/// without versioning, then syncs all affected tenants.
/// </summary>
public sealed class DirectApplyEditionFeaturesCommandHandler
    : IRequestHandler<DirectApplyEditionFeaturesCommand, Result>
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
