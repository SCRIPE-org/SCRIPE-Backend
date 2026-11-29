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
/// Finance correction. The original invoice and its original snapshot remain untouched; a reduced
/// balance becomes a credit balance, never an automatic refund.
/// </summary>
public sealed class ApplyReservationCommercialAdjustmentHandler(
    ICustomerInvoiceRepository invoices,
    ICustomerInvoiceAdjustmentRepository adjustments,
    IFinanceUnitOfWork unitOfWork,
    IPriceSnapshotFinanceReader priceSnapshots,
    ILogger<ApplyReservationCommercialAdjustmentHandler> logger
) : IDomainEventHandler<ReservationCommercialSnapshotChangedEvent>
{
    public async Task Handle(
        DomainEventNotification<ReservationCommercialSnapshotChangedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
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
            // The initial T06 event may still be in-flight. Throwing makes the outbox retry instead
            // of inventing a second invoice or silently losing the corrective fact.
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

        // Provider failures and the unique replacement-snapshot race deliberately escape to the
        // outbox retry. A fresh handler scope sees the committed immutable adjustment and no-ops.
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
