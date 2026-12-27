using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Application.EventHandlers;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Tests.EventHandlers;

public sealed class ApplyReservationCommercialAdjustmentHandlerTests
{
    [Fact]
    public async Task Handle_WritesImmutableDifferenceWithoutAutomaticRefund()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var previousSnapshotId = Guid.NewGuid();
        var replacementSnapshotId = Guid.NewGuid();
        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationId = reservationId,
            PriceSnapshotId = previousSnapshotId,
            InvoiceNumber = "INV-1",
            CurrencyCode = "USD",
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            TotalAmount = 100m,
            PaidAmount = 90m,
            Status = InvoiceStatus.PartiallyPaid,
        };
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var adjustments = Substitute.For<ICustomerInvoiceAdjustmentRepository>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        invoices
            .GetByReservationIdForTenantAsync(tenantId, reservationId, Arg.Any<CancellationToken>())
            .Returns(invoice);
        adjustments
            .GetByReplacementPriceSnapshotIdAsync(
                replacementSnapshotId,
                Arg.Any<CancellationToken>()
            )
            .Returns((CustomerInvoiceAdjustment?)null);
        snapshots
            .GetConfirmedDetailAsync(tenantId, previousSnapshotId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(Detail(previousSnapshotId, tenantId, reservationId, "USD", 100m))
            );
        snapshots
            .GetConfirmedDetailAsync(tenantId, replacementSnapshotId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(Detail(replacementSnapshotId, tenantId, reservationId, "USD", 80m))
            );

        CustomerInvoiceAdjustment? captured = null;
        await adjustments.AddAsync(
            Arg.Do<CustomerInvoiceAdjustment>(item => captured = item),
            Arg.Any<CancellationToken>()
        );
        var handler = new ApplyReservationCommercialAdjustmentHandler(
            invoices,
            adjustments,
            unitOfWork,
            snapshots,
            Substitute.For<ILogger<ApplyReservationCommercialAdjustmentHandler>>()
        );
        var @event = new ReservationCommercialSnapshotChangedEvent(
            tenantId,
            reservationId,
            previousSnapshotId,
            replacementSnapshotId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "T14",
            Guid.NewGuid()
        );

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotChangedEvent>(@event),
            CancellationToken.None
        );

        captured.Should().NotBeNull();
        captured!.Amount.Should().Be(-20m);
        captured.PreviousPriceSnapshotId.Should().Be(previousSnapshotId);
        invoice.AdjustmentAmount.Should().Be(-20m);
        invoice.CreditAmount.Should().Be(10m);
        invoice.Status.Should().Be(InvoiceStatus.CreditBalance);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReplayDoesNotReadSnapshotsOrMutateInvoice()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var previousSnapshotId = Guid.NewGuid();
        var replacementSnapshotId = Guid.NewGuid();
        var existing = new CustomerInvoiceAdjustment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PreviousPriceSnapshotId = previousSnapshotId,
            ReplacementPriceSnapshotId = replacementSnapshotId,
            TransitionCode = "T15",
        };
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var adjustments = Substitute.For<ICustomerInvoiceAdjustmentRepository>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        adjustments
            .GetByReplacementPriceSnapshotIdAsync(
                replacementSnapshotId,
                Arg.Any<CancellationToken>()
            )
            .Returns(existing);
        var handler = new ApplyReservationCommercialAdjustmentHandler(
            invoices,
            adjustments,
            unitOfWork,
            snapshots,
            Substitute.For<ILogger<ApplyReservationCommercialAdjustmentHandler>>()
        );
        var @event = new ReservationCommercialSnapshotChangedEvent(
            tenantId,
            reservationId,
            previousSnapshotId,
            replacementSnapshotId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "T15",
            Guid.NewGuid()
        );

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotChangedEvent>(@event),
            CancellationToken.None
        );

        await invoices
            .DidNotReceive()
            .GetByReservationIdForTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await snapshots
            .DidNotReceive()
            .GetConfirmedDetailAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static ConfirmedPriceSnapshotDetail Detail(
        Guid snapshotId,
        Guid tenantId,
        Guid reservationId,
        string currency,
        decimal total
    ) =>
        new(
            new ConfirmedPriceSnapshotSummary(
                snapshotId,
                tenantId,
                reservationId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                currency,
                total,
                true
            ),
            total,
            0m,
            0m,
            0m,
            [
                new ConfirmedPriceSnapshotLine(
                    Guid.NewGuid(),
                    "Repriced reservation",
                    CommercialSnapshotLineKind.Charge,
                    total,
                    1
                ),
            ]
        );
}
