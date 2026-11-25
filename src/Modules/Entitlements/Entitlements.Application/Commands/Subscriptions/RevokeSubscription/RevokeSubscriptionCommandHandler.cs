using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.RevokeSubscription;

/// <summary>Handler for RevokeSubscriptionCommand â€ cancels a subscription by ID.</summary>
/// <summary>
/// Represents the RevokeSubscriptionCommandHandler type.
/// </summary>
public sealed class RevokeSubscriptionCommandHandler
    : IRequestHandler<RevokeSubscriptionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IEditionRepository? _editionRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IFeatureRepository? _featureRepo;

    public RevokeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IFeatureOverrideRepository overrideRepo,
        ICurrentUser currentUser,
        IEditionRepository? editionRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null,
        IFeatureRepository? featureRepo = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _overrideRepo = overrideRepo;
        _currentUser = currentUser;
        _editionRepo = editionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _featureRepo = featureRepo;
    }

    public async Task<Result> Handle(RevokeSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid subscription ID.");
        var id = decryptedId.Value;

        var subscription = await _subscriptionRepo.GetByIdAsync(id, ct);
        if (subscription == null || subscription.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // G4: Verify the caller has access to this tenant's subscription.
        // Platform Root callers have TenantId == null (nullable Guid); tenant-scoped callers must own the subscription.
        if (
            _currentUser.TenantId is { } callerTenantId
            && callerTenantId != Guid.Empty
            && subscription.TenantId != callerTenantId
        )
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have access to this subscription."
            );

        if (
            await InternalProtectionGuard.IsInternalSubscriptionAsync(
                subscription,
                _tenantInfoResolver,
                _editionRepo,
                ct
            )
        )
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.IsActive = false; // G2: mark inactive on revoke
        subscription.EndDate = DateTime.UtcNow;

        // B5: Track full refund by default on admin revocation (for revenue reporting)
        subscription.RefundType = RefundType.Full;
        subscription.RefundedAt = DateTime.UtcNow;
        subscription.RefundReason = "Admin revocation";
        subscription.RefundAmount = subscription.TotalAmount;

        // Add-on revocation keeps the tenant's active Base subscription, overrides, and admins intact.
        if (subscription.Type == SubscriptionType.AddOn)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            _featureCache.InvalidateTenant(subscription.TenantId);

            if (_editionRepo is not null)
            {
                var snapshot =
                    await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                        subscription.TenantId,
                        _subscriptionRepo,
                        _editionRepo,
                        _overrideRepo,
                        _featureRepo,
                        ct: ct
                    );
                if (snapshot.BaseEditionId.HasValue)
                {
                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: subscription.TenantId,
                                EditionId: snapshot.BaseEditionId,
                                EditionName: snapshot.BaseEditionName,
                                EndDate: snapshot.BaseEndDate,
                                EffectiveFeatures: snapshot.EffectiveFeatures,
                                SubscriptionStatus: snapshot.SubscriptionStatus,
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );
                    return Result.Success();
                }
            }

            await _publisher.Publish(
                new DomainEventNotification<SubscriptionChangedEvent>(
                    new SubscriptionChangedEvent(
                        TenantId: subscription.TenantId,
                        EditionId: null,
                        EditionName: null,
                        EndDate: null,
                        EffectiveFeatures: new Dictionary<string, string>(),
                        SubscriptionStatus: "Revoked",
                        BundleExpansions: null
                    )
                ),
                ct
            );

            return Result.Success();
        }

        // Soft-delete all tenant overrides AND their cost adjustments on Base revocation
        await _overrideRepo.SoftDeleteByTenantAsync(subscription.TenantId, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate feature cache for the tenant
        _featureCache.InvalidateTenant(subscription.TenantId);

        // Publish cancel event to deactivate admins
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(TenantId: subscription.TenantId, Reason: "Revoked")
            ),
            ct
        );

        // Publish fail-closed revocation status to clear tenant permissions
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: subscription.TenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    SubscriptionStatus: "Revoked",
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}
