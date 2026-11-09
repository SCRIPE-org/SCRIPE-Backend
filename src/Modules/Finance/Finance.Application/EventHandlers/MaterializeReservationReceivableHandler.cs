using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Finance.Application.EventHandlers;

/// <summary>
/// Materializes the initial Finance receivable from the immutable CatalogPricing snapshot after
/// RSB has durably completed T06. The handler consumes RSB's transactional outbox event; it never
/// receives an RSB DbContext, repository, or entity.
///
/// Delivery is at least once. The event receipt is persisted in the Finance context with the
/// invoice and lines; the tenant/reservation unique index remains a separate business invariant.
/// A temporarily unavailable or not-yet-bound Catalog snapshot is deliberately rethrown so the
/// outbox retries instead of creating invented commercial data.
/// </summary>
public sealed class MaterializeReservationReceivableHandler(
    ICustomerInvoiceRepository invoices,
    ICustomerInvoiceLineRepository lines,
    IFinanceUnitOfWork unitOfWork,
    IPriceSnapshotFinanceReader priceSnapshots,
    ILogger<MaterializeReservationReceivableHandler> logger
) : IDomainEventHandler<ReservationCommercialSnapshotBoundEvent>
{
    private const string ConsumerName = "finance.reservation-receivable.v1";

    public async Task Handle(
        DomainEventNotification<ReservationCommercialSnapshotBoundEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        if (await unitOfWork.HasConsumedEventAsync(@event.EventId, ConsumerName, ct))
        {
            logger.LogDebug(
                "Reservation receivable event receipt already exists; skipping delivery."
            );
            return;
        }

        var existing = await invoices.GetByReservationIdForTenantAsync(
            @event.TenantId,
            @event.ReservationId,
            ct
        );
        if (existing is not null)
        {
            if (
                existing.PriceSnapshotId != @event.PriceSnapshotId
                || existing.PayerPartyId != @event.PayerPartyId
                || existing.SchedulableResourceId != @event.SchedulableResourceId
                || existing.FacilityResourceProfileId != @event.FacilityResourceProfileId
            )
            {
                throw new InvalidOperationException(
                    $"Existing Finance invoice {existing.Id} conflicts with the commercial snapshot event for reservation {@event.ReservationId}."
                );
            }

            // Preserve event-level dedup for deliveries whose business effect predates the inbox
            // receipt (for example, events committed before this consumer receipt was introduced).
            unitOfWork.RecordConsumedEvent(@event.EventId, ConsumerName);
            await unitOfWork.SaveChangesAsync(ct);

            logger.LogInformation(
                "Finance receivable materialization replay ignored. TenantId={TenantId} ReservationId={ReservationId} InvoiceId={InvoiceId}",
                @event.TenantId,
                @event.ReservationId,
                existing.Id
            );
            return;
        }

        var snapshotResult = await priceSnapshots.GetConfirmedDetailAsync(
            @event.TenantId,
            @event.PriceSnapshotId,
            ct
        );
        if (!snapshotResult.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Bound commercial snapshot {@event.PriceSnapshotId} was unavailable while materializing reservation {@event.ReservationId}. Code={snapshotResult.Error.Code}"
            );
        }

        var snapshot = snapshotResult.Value;
        if (
            snapshot.Summary.ReservationId != @event.ReservationId
            || snapshot.Summary.ResourceId != @event.SchedulableResourceId
            || snapshot.Summary.PayerPartyId != @event.PayerPartyId
            || !snapshot.Summary.IsBound
            || snapshot.Lines.Count == 0
            || snapshot.Lines.Sum(line => line.Amount) != snapshot.Summary.GrandTotal
        )
        {
            throw new InvalidOperationException(
                $"Commercial snapshot {@event.PriceSnapshotId} does not match its confirmed reservation event or is internally inconsistent."
            );
        }

        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = @event.TenantId,
            InvoiceNumber = await FinanceHandlerSupport.GenerateInvoiceNumberAsync(invoices, ct),
            Status = InvoiceStatus.Issued,
            CustomerPartyId = @event.CustomerPartyId,
            PayerPartyId = @event.PayerPartyId,
            ReservationId = @event.ReservationId,
            PriceSnapshotId = @event.PriceSnapshotId,
            SchedulableResourceId = @event.SchedulableResourceId,
            FacilityResourceProfileId = @event.FacilityResourceProfileId,
            CurrencyCode = snapshot.Summary.CurrencyCode,
            SubtotalAmount = snapshot.SubtotalAmount,
            DiscountAmount = snapshot.DiscountAmount,
            TaxAmount = snapshot.TaxAmount,
            TotalAmount = snapshot.Summary.GrandTotal,
            PaidAmount = 0m,
            IssuedAtUtc = DateTime.UtcNow,
            Source = "ResourceSchedulingBooking.T06",
            SourceReference = @event.PriceSnapshotId.ToString("N"),
        };

        await invoices.AddAsync(invoice, ct);
        foreach (var sourceLine in snapshot.Lines.OrderBy(line => line.SortOrder))
        {
            var line = ToInvoiceLine(sourceLine, invoice.Id, @event.TenantId);
            await lines.AddAsync(line, ct);
        }

        // The Inbox receipt and receivable share this Finance DbContext and SaveChanges transaction.
        // No catch here: a unique-index collision or temporary provider failure must leave the
        // source outbox message unprocessed for retry; a fresh delivery observes the committed
        // receipt and becomes a no-op.
        unitOfWork.RecordConsumedEvent(@event.EventId, ConsumerName);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
            "Finance receivable materialized from confirmed booking snapshot. TenantId={TenantId} ReservationId={ReservationId} SnapshotId={SnapshotId} InvoiceId={InvoiceId} Currency={Currency} TotalAmount={TotalAmount}",
            @event.TenantId,
            @event.ReservationId,
            @event.PriceSnapshotId,
            invoice.Id,
            invoice.CurrencyCode,
            invoice.TotalAmount
        );
    }

    private static CustomerInvoiceLine ToInvoiceLine(
        ConfirmedPriceSnapshotLine source,
        Guid invoiceId,
        Guid tenantId
    )
    {
        var lineType = source.Kind switch
        {
            CommercialSnapshotLineKind.Discount => InvoiceLineType.Discount,
            CommercialSnapshotLineKind.Tax => InvoiceLineType.Tax,
            CommercialSnapshotLineKind.RoundingAdjustment => InvoiceLineType.Adjustment,
            _ => InvoiceLineType.Charge,
        };

        var unitAmount = 0m;
        var discountAmount = 0m;
        var taxAmount = 0m;
        switch (source.Kind)
        {
            case CommercialSnapshotLineKind.Discount:
                discountAmount = Math.Abs(source.Amount);
                break;
            case CommercialSnapshotLineKind.Tax:
                taxAmount = source.Amount;
                break;
            default:
                if (source.Amount >= 0m)
                    unitAmount = source.Amount;
                else
                    discountAmount = Math.Abs(source.Amount);
                break;
        }

        return new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            InvoiceId = invoiceId,
            Description = source.Description,
            LineType = lineType,
            Quantity = 1m,
            UnitAmount = unitAmount,
            DiscountAmount = discountAmount,
            TaxAmount = taxAmount,
            TotalAmount = source.Amount,
            SortOrder = source.SortOrder,
            PriceSnapshotLineId = source.PriceSnapshotLineId,
        };
    }
}
