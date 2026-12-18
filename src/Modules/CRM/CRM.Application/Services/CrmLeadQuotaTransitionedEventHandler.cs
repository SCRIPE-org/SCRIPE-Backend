using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using CRM.Application.Common;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Durable Outbox consumer for <see cref="CrmLeadQuotaTransitionedEvent"/>.
/// Recovers standing <c>CRM.MaxLeads</c> quota synchronization whenever post-commit settlement fails
/// transiently, while deduplicating via <see cref="ICrmLeadRepository.HasQuotaSettlementCompletedAsync"/>
/// and converging on committed lead count so retries and overlapping transitions remain exact.
/// </summary>
public sealed class CrmLeadQuotaTransitionedEventHandler
    : IDomainEventHandler<CrmLeadQuotaTransitionedEvent>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly IQuotaCounterService? _quotaCounterService;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmLeadQuotaTransitionedEventHandler"/> class.
    /// </summary>
    public CrmLeadQuotaTransitionedEventHandler(
        ICrmLeadRepository leadRepository,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _leadRepository = leadRepository;
        _quotaCounterService = quotaCounterService;
    }

    /// <inheritdoc />
    public async Task Handle(
        DomainEventNotification<CrmLeadQuotaTransitionedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var evt = notification.Event;
        if (evt.TenantId == Guid.Empty || _quotaCounterService is null)
            return;

        var reservation = new LeadQuotaReservation(
            Reserved: evt.ReservationLeaseId.HasValue,
            LeaseId: evt.ReservationLeaseId,
            IsLegacyHold: false
        );

        await CrmLeadQuotaSettlementHelper.SettleAfterCommitAsync(
            _quotaCounterService,
            _leadRepository,
            evt.TenantId,
            evt.WasCounted,
            evt.IsCounted,
            reservation,
            evt.EventId,
            throwOnFailure: true,
            ct: cancellationToken
        );
    }
}
