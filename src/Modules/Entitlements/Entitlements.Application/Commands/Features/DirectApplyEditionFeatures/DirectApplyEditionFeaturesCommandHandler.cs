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
    private readonly IFeatureOverrideRepository? _overrideRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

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
        ILogger<DirectApplyEditionFeaturesCommandHandler> logger,
        IFeatureOverrideRepository? overrideRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null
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
        _overrideRepo = overrideRepo;
        _tenantInfoResolver = tenantInfoResolver;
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

        // Resolve featureName → featureId from loaded features (including soft-deleted rows so
        // re-enabling does not violate the unfiltered (EditionId, FeatureId) unique index).
        var nameToFeature = edition
            .Features.Where(f => f.Feature != null)
            .GroupBy(f => f.Feature.Name)
            .ToDictionary(
                g => g.Key,
                g => g.FirstOrDefault(f => !f.IsDeleted) ?? g.First()
            );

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
                    var existingRow = edition.Features.FirstOrDefault(f =>
                        f.FeatureId == featureDef.Id
                    );
                    if (existingRow is not null)
                    {
                        existingRow.Feature ??= featureDef;
                        existingRow.IsDeleted = false;
                        existingRow.DeletedAt = null;
                        existingRow.DeletedBy = null;
                        existingRow.IsActive = true;
                        existingRow.Value = request.FeatureValues.TryGetValue(name, out var val)
                            ? val
                            : featureDef.DefaultValue;
                        nameToFeature[name] = existingRow;
                    }
                    else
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
        }

        // Apply each feature change
        foreach (var (featureName, value) in request.FeatureValues)
        {
            if (nameToFeature.TryGetValue(featureName, out var ef))
            {
                if (ef.IsDeleted)
                {
                    ef.IsDeleted = false;
                    ef.DeletedAt = null;
                    ef.DeletedBy = null;
                    ef.IsActive = true;
                }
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
                    if (ef.IsDeleted)
                    {
                        ef.IsDeleted = false;
                        ef.DeletedAt = null;
                        ef.DeletedBy = null;
                        ef.IsActive = true;
                    }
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
                    if (ef.IsDeleted)
                    {
                        ef.IsDeleted = false;
                        ef.DeletedAt = null;
                        ef.DeletedBy = null;
                        ef.IsActive = true;
                    }
                    ef.IsHighlight = isHighlight;
                    ef.HighlightOrder = highlightOrder;
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        await EffectiveFeatureMapBuilder.SyncEditionTenantsAsync(
            edition,
            _subscriptionRepo,
            _editionRepo,
            _overrideRepo,
            _featureRepo,
            _featureCache,
            _publisher,
            _tenantInfoResolver,
            _currentUser.Id ?? Guid.Empty,
            ct
        );

        _logger.LogInformation(
            "Direct-applied features to edition {EditionId} and synced active subscribers",
            editionId
        );

        return Result.Success();
    }
}
