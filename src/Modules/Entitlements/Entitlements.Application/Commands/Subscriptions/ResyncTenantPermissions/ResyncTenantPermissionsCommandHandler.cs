using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.ResyncTenantPermissions;

/// <summary>
/// Handler for ResyncTenantPermissionsCommand — re-publishes SubscriptionChangedEvent
/// to force Identity module to resync TenantPermissions and super admin role permissions.
/// Used for data backfill on older tenants that were created before the permission sync fix.
/// </summary>
public sealed class ResyncTenantPermissionsCommandHandler
    : IRequestHandler<ResyncTenantPermissionsCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<ResyncTenantPermissionsCommandHandler> _logger;
    private readonly IFeatureOverrideRepository? _overrideRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public ResyncTenantPermissionsCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<ResyncTenantPermissionsCommandHandler> logger,
        IFeatureOverrideRepository? overrideRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
        _overrideRepo = overrideRepo;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(ResyncTenantPermissionsCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        // Find the current active subscription
        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l["subscription.noActiveToResync"]);

        // Load the edition with features
        var edition = await _editionRepo.GetWithFeaturesAsync(subscription.EditionId, ct);
        if (edition == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var isInternalTenant = await InternalProtectionGuard.IsInternalTenantAsync(
            tenantId,
            _tenantInfoResolver,
            ct
        );
        if (
            isInternalTenant
            && (subscription.Status != SubscriptionStatus.Active || !edition.IsInternal)
        )
        {
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);
        }

        // Build effective features map (edition features merged with active non-deleted overrides)
        var overrides = _overrideRepo is not null
            ? await _overrideRepo.GetByTenantAsync(tenantId, ct)
            : null;
        var effectiveFeatures = EffectiveFeatureMapBuilder.Build(edition, overrides);

        // Re-publish SubscriptionChangedEvent — Identity module will resync everything
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: edition.Id,
                    EditionName: edition.Name,
                    EndDate: subscription.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    SubscriptionStatus: subscription.Status.ToString(), // GAP-L5 FIX: use real status
                    AssignedByAdminId: _currentUser.Id ?? Guid.Empty,
                    BundleExpansions: null
                )
            ),
            ct
        );

        // Invalidate caches
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogInformation(
            "Resynced permissions for tenant {TenantId} from edition {EditionName} ({EditionId}). Features: {FeatureCount}",
            tenantId,
            edition.Name,
            edition.Id,
            effectiveFeatures.Count
        );

        return Result.Success();
    }
}
