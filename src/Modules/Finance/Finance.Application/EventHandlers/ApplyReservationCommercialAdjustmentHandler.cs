using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Finance.Application.EventHandlers;

/// <summary>
/// Applies T14/T15's difference between two immutable CatalogPricing snapshots as an immutable
/// Finance correction, gating side effects on <c>Finance.Enabled</c>.
/// </summary>
public sealed class ApplyReservationCommercialAdjustmentHandler(
    ICustomerInvoiceRepository invoices,
    ICustomerInvoiceAdjustmentRepository adjustments,
    IFinanceUnitOfWork unitOfWork,
    IPriceSnapshotFinanceReader priceSnapshots,
    ILogger<ApplyReservationCommercialAdjustmentHandler> logger,
    IFeatureChecker? featureChecker = null
) : IDomainEventHandler<ReservationCommercialSnapshotChangedEvent>
{
    public async Task Handle(
        DomainEventNotification<ReservationCommercialSnapshotChangedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        if (
            featureChecker is not null
            && !await featureChecker.IsEnabledAsync(@event.TenantId, "Finance.Enabled", ct)
        )
        {
            logger.LogDebug(
                "Finance.Enabled is disabled for tenant {TenantId}; skipping commercial adjustment for reservation {ReservationId}.",
                @event.TenantId,
                @event.ReservationId
            );
            return;
        }

        var existing = await adjustments.GetByReplacementPriceSnapshotIdAsync(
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

            logger.LogInformation(
                "Finance commercial adjustment replay ignored. TenantId={TenantId} ReservationId={ReservationId} ReplacementSnapshotId={SnapshotId}",
                @event.TenantId,
                @event.ReservationId,
                @event.PriceSnapshotId
            );
            return;
        }

        var invoice = await invoices.GetByReservationIdForTenantAsync(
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

        var previousResult = await priceSnapshots.GetConfirmedDetailAsync(
            @event.TenantId,
            @event.PreviousPriceSnapshotId,
            ct
        );
        var replacementResult = await priceSnapshots.GetConfirmedDetailAsync(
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
        await adjustments.AddAsync(adjustment, ct);

        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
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
