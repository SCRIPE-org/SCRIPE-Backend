// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;

/// <summary>Handler for PublishEditionVersionCommand — starts rollout.</summary>
/// <summary>
/// Represents the PublishEditionVersionCommandHandler type.
/// </summary>
public sealed class PublishEditionVersionCommandHandler
    : IRequestHandler<PublishEditionVersionCommand, Result>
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
    private readonly ITenantHierarchyService _hierarchyService;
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
        ITenantHierarchyService hierarchyService,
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
        _hierarchyService = hierarchyService;
        _logger = logger;
    }

    public async Task<Result> Handle(PublishEditionVersionCommand request, CancellationToken ct)
    {
        var decryptedEditionId = _idEncryption.TryDecrypt(request.EditionId);
        var decryptedVersionId = _idEncryption.TryDecrypt(request.VersionId);
        if (
            decryptedEditionId is null
            || decryptedEditionId == Guid.Empty
            || decryptedVersionId is null
            || decryptedVersionId == Guid.Empty
        )
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition version") }]
            );
        var editionId = decryptedEditionId.Value;
        var versionId = decryptedVersionId.Value;

        var edition = await _editionRepo.GetWithFeaturesAndVersionsTrackedAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        if (edition.IsInternal)
            return InternalProtectionGuard.ForbiddenEdition(_l);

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

            // GAP-M2 FIX: Re-provision QuotaCounter rows with new edition feature limits.
            // Without this, quota limits (e.g. MaxAdminsPerTenant) don't update after rollout.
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
                    "GAP-M2: Failed to re-provision quota counters for tenant {TenantId} during edition version rollout.",
                    sub.TenantId
                );
                // Non-fatal: permissions will be correct; quotas may lag until next reconciliation job.
            }
        }

        _logger.LogInformation(
            "Synced {Count} tenants after edition version rollout for edition {EditionId}",
            activeSubscriptions.Count,
            edition.Id
        );
    }
}
