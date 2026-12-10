using Core.Application.Events;
using Core.Domain.Events;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Provisions the default Deal &amp; Lead CRM pipeline catalog when a tenant activates
/// or upgrades a subscription containing <c>CRM.Enabled</c>.
/// </summary>
public sealed class CrmTenantPipelineBootstrapHandler
    : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ICrmPipelineRepository _pipelineRepository;

    public CrmTenantPipelineBootstrapHandler(ICrmPipelineRepository pipelineRepository)
    {
        _pipelineRepository = pipelineRepository;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var evt = notification.Event;
        if (evt.TenantId == Guid.Empty || evt.IsRevocation)
        {
            return;
        }

        var crmEnabled =
            evt.EffectiveFeatures is null
            || evt.EffectiveFeatures.Count == 0
            || !evt.EffectiveFeatures.TryGetValue("CRM.Enabled", out var val)
            || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);

        if (!crmEnabled)
        {
            return;
        }

        await _pipelineRepository.EnsureSeedCatalogAsync(evt.TenantId, cancellationToken);
    }
}
