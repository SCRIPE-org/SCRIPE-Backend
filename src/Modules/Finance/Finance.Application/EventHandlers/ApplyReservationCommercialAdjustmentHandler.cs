using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Application.EventHandlers;

/// <summary>
/// Applies T14/T15's difference between two immutable CatalogPricing snapshots as an immutable
/// Finance correction, gating side effects on <c>Finance.Enabled</c>.
/// </summary>
public sealed class ApplyReservationCommercialAdjustmentHandler
    : IDomainEventHandler<ReservationCommercialSnapshotChangedEvent>
{
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceAdjustmentRepository _adjustments;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILogger<ApplyReservationCommercialAdjustmentHandler> _logger;
    private readonly IPriceSnapshotFinanceReader? _priceSnapshots;
    private readonly IFeatureChecker? _featureChecker;

    [ActivatorUtilitiesConstructor]
    public ApplyReservationCommercialAdjustmentHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceAdjustmentRepository adjustments,
        IFinanceUnitOfWork unitOfWork,
        ILogger<ApplyReservationCommercialAdjustmentHandler> logger,
        IPriceSnapshotFinanceReader? priceSnapshots = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _invoices = invoices;
        _adjustments = adjustments;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _priceSnapshots = priceSnapshots;
        _featureChecker = featureChecker;
    }

    public ApplyReservationCommercialAdjustmentHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceAdjustmentRepository adjustments,
        IFinanceUnitOfWork unitOfWork,
        IPriceSnapshotFinanceReader? priceSnapshots,
        ILogger<ApplyReservationCommercialAdjustmentHandler> logger,
        IFeatureChecker? featureChecker = null
    )
        : this(invoices, adjustments, unitOfWork, logger, priceSnapshots, featureChecker) { }

    public async Task Handle(
        DomainEventNotification<ReservationCommercialSnapshotChangedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(@event.TenantId, "Finance.Enabled", ct)
        )
        {
            _logger.LogDebug(
                "Finance.Enabled is disabled for tenant {TenantId}; skipping commercial adjustment for reservation {ReservationId}.",
                @event.TenantId,
                @event.ReservationId
            );
            return;
        }

        if (_priceSnapshots is null)
        {
            _logger.LogWarning(
                "CatalogPricing snapshot reader is unavailable; skipping commercial adjustment for reservation {ReservationId} with 0 DB writes.",
                @event.ReservationId
            );
            return;
        }

        var existing = await _adjustments.GetByReplacementPriceSnapshotIdAsync(
            @event.PriceSnapshotId,
            ct
        );
        if (existing is not null)
        {
            if (
                existing.PreviousPriceSnapshotId != @event.PreviousPriceSnapshotId
                || existing.TransitionCode != @event.TransitionCode
            )
            {
                throw new InvalidOperationException(
                    $"Finance adjustment {existing.Id} conflicts with the reservation commercial change for snapshot {@event.PriceSnapshotId}."
                );
            }

            _logger.LogInformation(
                "Finance commercial adjustment replay ignored. TenantId={TenantId} ReservationId={ReservationId} ReplacementSnapshotId={SnapshotId}",
                @event.TenantId,
                @event.ReservationId,
                @event.PriceSnapshotId
            );
            return;
        }

        var invoice = await _invoices.GetByReservationIdForTenantAsync(
            @event.TenantId,
            @event.ReservationId,
            ct
        );
        if (invoice is null)
        {
            throw new InvalidOperationException(
                $"Finance invoice is not yet available for reservation {@event.ReservationId} while applying its commercial adjustment."
            );
        }

        var previousResult = await _priceSnapshots.GetConfirmedDetailAsync(
            @event.TenantId,
            @event.PreviousPriceSnapshotId,
            ct
        );
        var replacementResult = await _priceSnapshots.GetConfirmedDetailAsync(
            @event.TenantId,
            @event.PriceSnapshotId,
            ct
        );
        if (!previousResult.IsSuccess || !replacementResult.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Bound commercial snapshots were unavailable for reservation {@event.ReservationId} adjustment. Previous={previousResult.Error.Code}; Replacement={replacementResult.Error.Code}"
            );
        }

        var previous = previousResult.Value.Summary;
        var replacement = replacementResult.Value.Summary;
        if (
            !previous.IsBound
            || !replacement.IsBound
            || previous.ReservationId != @event.ReservationId
            || replacement.ReservationId != @event.ReservationId
            || !string.Equals(
                previous.CurrencyCode,
                replacement.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
            || !string.Equals(
                invoice.CurrencyCode,
                replacement.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidOperationException(
                $"Commercial snapshots for reservation {@event.ReservationId} are not a valid Finance adjustment pair."
            );
        }

        var adjustment = new CustomerInvoiceAdjustment
        {
            Id = Guid.NewGuid(),
            TenantId = @event.TenantId,
            CustomerInvoiceId = invoice.Id,
            PreviousPriceSnapshotId = @event.PreviousPriceSnapshotId,
            ReplacementPriceSnapshotId = @event.PriceSnapshotId,
            Amount = replacement.GrandTotal - previous.GrandTotal,
            TransitionCode = @event.TransitionCode,
            AdjustedAtUtc = DateTime.UtcNow,
            AdjustedByActorId = @event.ChangedByActorId,
        };

        invoice.AdjustmentAmount += adjustment.Amount;
        invoice.RefreshSettlementStatus();
        invoice.Version++;
        await _adjustments.AddAsync(adjustment, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Finance commercial adjustment applied. TenantId={TenantId} ReservationId={ReservationId} InvoiceId={InvoiceId} PreviousSnapshotId={PreviousSnapshotId} ReplacementSnapshotId={ReplacementSnapshotId} Amount={Amount} TransitionCode={TransitionCode}",
            @event.TenantId,
            @event.ReservationId,
            invoice.Id,
            @event.PreviousPriceSnapshotId,
            @event.PriceSnapshotId,
            adjustment.Amount,
            @event.TransitionCode
        );
    }
}
