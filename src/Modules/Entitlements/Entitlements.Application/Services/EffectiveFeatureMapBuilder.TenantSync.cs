using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

public static partial class EffectiveFeatureMapBuilder
{
    /// <summary>
    /// Unified result of computing effective tenant features and base subscription metadata
    /// across all active/trialing subscriptions, pack expansions, active feature defaults,
    /// overrides, and marketing-only invariants.
    /// </summary>
    public sealed record TenantEffectiveFeatureSnapshot(
        Guid TenantId,
        Guid? BaseEditionId,
        string? BaseEditionName,
        DateTime? BaseEndDate,
        string SubscriptionStatus,
        Dictionary<string, string> EffectiveFeatures
    );

    /// <summary>
    /// Computes the exact effective feature map and base subscription metadata for a tenant,
    /// maintaining strict precedence parity with runtime <see cref="IFeatureChecker"/> resolution:
    /// (1) active/trialing subscriptions (<c>Base &gt; Trial &gt; AddOn</c>),
    /// (2) <see cref="FeaturePackExpansion.ApplyVenuePackDefaults"/>,
    /// (3) active <see cref="Feature.DefaultValue"/> defaults,
    /// (4) active <see cref="TenantFeatureOverride"/> values, and
    /// (5) <see cref="Feature.IsMarketingOnly"/> reset to <c>DefaultValue</c> enforced last.
    /// </summary>
    public static async Task<TenantEffectiveFeatureSnapshot> BuildTenantEffectiveFeaturesAsync(
        Guid tenantId,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IFeatureOverrideRepository? overrideRepo = null,
        IFeatureRepository? featureRepo = null,
        Edition? updatedEdition = null,
        TenantSubscription? fallbackSubscription = null,
        CancellationToken ct = default
    )
    {
        var allFeatures = featureRepo is not null
            ? await featureRepo.GetAllActiveAsync(ct)
            : Array.Empty<Feature>();
        var featureNamesById = new Dictionary<Guid, string>();
        foreach (var feature in allFeatures)
        {
            if (!feature.IsDeleted && !string.IsNullOrEmpty(feature.Name))
                featureNamesById[feature.Id] = feature.Name;
        }

        var activeSubs = (await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct))
            .Where(s =>
                !s.IsDeleted && s.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
            )
            .ToList();

        if (
            fallbackSubscription is not null
            && !fallbackSubscription.IsDeleted
            && fallbackSubscription.Status
                is SubscriptionStatus.Active
                    or SubscriptionStatus.Trialing
            && activeSubs.All(s => s.Id != fallbackSubscription.Id)
        )
        {
            activeSubs.Add(fallbackSubscription);
        }

        if (!activeSubs.Any(s => s.Type != SubscriptionType.AddOn))
        {
            var activeBase = await subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
            if (
                activeBase is not null
                && !activeBase.IsDeleted
                && activeBase.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
                && activeSubs.All(s => s.Id != activeBase.Id)
            )
            {
                activeSubs.Add(activeBase);
            }
        }

        if (activeSubs.Count == 0)
        {
            return new TenantEffectiveFeatureSnapshot(
                TenantId: tenantId,
                BaseEditionId: null,
                BaseEditionName: null,
                BaseEndDate: null,
                SubscriptionStatus: "Canceled",
                EffectiveFeatures: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            );
        }

        var orderedSubs = activeSubs
            .OrderBy(s =>
                s.Type == SubscriptionType.AddOn ? 2
                : s.Type == SubscriptionType.Trial ? 1
                : 0
            )
            .ThenBy(s => s.StartDate)
            .ToList();

        var editions = new List<Edition>(orderedSubs.Count);
        Edition? baseEdition = null;
        var baseSub = orderedSubs.FirstOrDefault(s => s.Type != SubscriptionType.AddOn)
            ?? orderedSubs[0];

        foreach (var sub in orderedSubs)
        {
            Edition? edition = null;
            if (updatedEdition is not null && sub.EditionId == updatedEdition.Id)
            {
                edition = updatedEdition;
            }
            else if (sub.Edition is not null && sub.Edition.Features.Count > 0)
            {
                edition = sub.Edition;
            }
            else
            {
                edition = await editionRepo.GetWithFeaturesAsync(sub.EditionId, ct) ?? sub.Edition;
            }

            if (edition is null)
                continue;

            editions.Add(edition);
            if (sub.Id == baseSub.Id || (baseEdition is null && sub.EditionId == baseSub.EditionId))
                baseEdition = edition;
        }

        if (baseEdition is null)
        {
            baseEdition =
                updatedEdition is not null && baseSub.EditionId == updatedEdition.Id
                    ? updatedEdition
                    : baseSub.Edition ?? await editionRepo.GetByIdAsync(baseSub.EditionId, ct);
        }

        var overrides = overrideRepo is not null
            ? await overrideRepo.GetByTenantAsync(tenantId, ct)
            : Array.Empty<TenantFeatureOverride>();

        var effectiveFeatures = BuildFromEditions(
            editions,
            overrides,
            featureNamesById.Count > 0 ? featureNamesById : null,
            allFeatures: allFeatures.Count > 0 ? allFeatures : null
        );

        return new TenantEffectiveFeatureSnapshot(
            TenantId: tenantId,
            BaseEditionId: baseSub.EditionId,
            BaseEditionName: baseEdition?.Name,
            BaseEndDate: baseSub.EndDate,
            SubscriptionStatus: baseSub.Status.ToString(),
            EffectiveFeatures: effectiveFeatures
        );
    }

    /// <summary>
    /// Invalidates tenant feature cache, recomputes merged effective features, and publishes a
    /// <see cref="SubscriptionChangedEvent"/> with Base subscription metadata (after DB commit).
    /// </summary>
    public static async Task PublishTenantFeatureSyncAsync(
        Guid tenantId,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IFeatureOverrideRepository? overrideRepo,
        IFeatureRepository? featureRepo,
        IFeatureCache featureCache,
        IPublisher publisher,
        Guid assignedByAdminId = default,
        Edition? updatedEdition = null,
        TenantSubscription? fallbackSubscription = null,
        CancellationToken ct = default
    )
    {
        featureCache.InvalidateTenant(tenantId);

        var snapshot = await BuildTenantEffectiveFeaturesAsync(
            tenantId,
            subscriptionRepo,
            editionRepo,
            overrideRepo,
            featureRepo,
            updatedEdition,
            fallbackSubscription,
            ct
        );

        await publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: snapshot.BaseEditionId,
                    EditionName: snapshot.BaseEditionName,
                    EndDate: snapshot.BaseEndDate,
                    EffectiveFeatures: snapshot.EffectiveFeatures,
                    SubscriptionStatus: snapshot.SubscriptionStatus,
                    AssignedByAdminId: assignedByAdminId,
                    BundleExpansions: null
                )
            ),
            ct
        );
    }

    /// <summary>
    /// Recomputes effective features and publishes <see cref="SubscriptionChangedEvent"/> for every
    /// distinct active tenant subscribed to <paramref name="edition"/> (skipping internal tenants
    /// when <paramref name="edition"/> is non-internal).
    /// </summary>
    public static async Task SyncEditionTenantsAsync(
        Edition edition,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IFeatureOverrideRepository? overrideRepo,
        IFeatureRepository? featureRepo,
        IFeatureCache featureCache,
        IPublisher publisher,
        ITenantInfoResolver? tenantInfoResolver = null,
        Guid assignedByAdminId = default,
        CancellationToken ct = default
    )
    {
        var activeSubscriptions = await subscriptionRepo.GetActiveSubscriptionsByEditionAsync(
            edition.Id,
            ct
        );
        if (activeSubscriptions.Count == 0)
            return;

        IReadOnlySet<Guid>? internalTenantIds = null;
        if (!edition.IsInternal && tenantInfoResolver is not null)
        {
            internalTenantIds = await tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        }

        foreach (var sub in activeSubscriptions.DistinctBy(s => s.TenantId))
        {
            if (internalTenantIds is not null && internalTenantIds.Contains(sub.TenantId))
                continue;

            await PublishTenantFeatureSyncAsync(
                sub.TenantId,
                subscriptionRepo,
                editionRepo,
                overrideRepo,
                featureRepo,
                featureCache,
                publisher,
                assignedByAdminId: assignedByAdminId,
                updatedEdition: edition,
                fallbackSubscription: sub,
                ct: ct
            );
        }
    }
}
