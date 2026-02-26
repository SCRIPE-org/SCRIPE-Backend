using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionChangedEvent emitted by the Entitlements module.
/// Updates the tenant's permissions in the Identity module based on the new subscription.
/// </summary>
public sealed class SubscriptionChangedEventHandler : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ITenantPermissionManager _tenantPermissionManager;
    private readonly ITenantRepository _tenantRepository;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionChangedEventHandler> _logger;

    public SubscriptionChangedEventHandler(
        ITenantPermissionManager tenantPermissionManager,
        ITenantRepository tenantRepository,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork,
        ILogger<SubscriptionChangedEventHandler> logger
    )
    {
        _tenantPermissionManager = tenantPermissionManager;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var @event = notification.Event;

        _logger.LogInformation(
            "Handling SubscriptionChangedEvent for Tenant {TenantId}. EditionId: {EditionId}",
            @event.TenantId,
            @event.EditionId
        );

        try
        {
            // Update cached Edition info on the Tenant Entity
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            if (tenant != null)
            {
                tenant.EditionName = @event.EditionName;
                tenant.EditionEndDate = @event.EndDate;
                // Since this runs in a MediatR handler during an HTTP request,
                // the wrapping unit of work might not be active if this is handled asynchronously.
                // We'll call save directly to be safe.
                _tenantRepository.Update(tenant);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            var enabledModules = @event
                .EffectiveFeatures.Where(kvp => kvp.Value?.ToLower() == "true")
                .Select(kvp => kvp.Key.Split('.')[0])
                .Distinct()
                .ToList();

            var result = await _tenantPermissionManager.SyncPermissionsForModulesAsync(
                @event.TenantId,
                enabledModules,
                @event.AssignedByAdminId, // Admin who assigned the edition
                cancellationToken
            );

            _logger.LogInformation(
                "Successfully updated permissions for Tenant {TenantId} based on new subscription. Added: {Added}, Removed: {Removed}",
                @event.TenantId,
                result.Added,
                result.Removed
            );

            // ── Bundle Expansion Processing ──
            if (@event.BundleExpansions?.Count > 0)
            {
                var allGrantCodes = @event
                    .BundleExpansions.SelectMany(b => b.GrantPermissionCodes)
                    .ToHashSet();
                var allDenyCodes = @event
                    .BundleExpansions.SelectMany(b => b.DenyPermissionCodes)
                    .ToHashSet();

                // Deny trumps grant across all bundles
                allGrantCodes.ExceptWith(allDenyCodes);

                var bundleResult = await _tenantPermissionManager.SyncBundlePermissionsAsync(
                    @event.TenantId,
                    allGrantCodes,
                    allDenyCodes,
                    @event.AssignedByAdminId, // Admin who assigned the edition
                    cancellationToken
                );

                _logger.LogInformation(
                    "Bundle expansion for Tenant {TenantId}: +{Added} -{Removed} from {BundleCount} bundles",
                    @event.TenantId,
                    bundleResult.Added,
                    bundleResult.Removed,
                    @event.BundleExpansions.Count
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating permissions for Tenant {TenantId} during SubscriptionChangedEvent processing.",
                @event.TenantId
            );

            // Re-throw to let MediatR or the outbox handle it, depending on the architecture
            throw;
        }
    }
}
