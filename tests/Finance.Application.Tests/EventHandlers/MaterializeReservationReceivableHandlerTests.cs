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

public sealed class MaterializeReservationReceivableHandlerTests
{
    [Fact]
    public async Task Handle_MaterializesExactlyOneReceivableFromTheBoundSnapshot()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        invoices
            .GetByReservationIdForTenantAsync(tenantId, reservationId, Arg.Any<CancellationToken>())
            .Returns((CustomerInvoice?)null);
        invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        snapshots
            .GetConfirmedDetailAsync(tenantId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ConfirmedPriceSnapshotDetail(
                        new ConfirmedPriceSnapshotSummary(
                            snapshotId,
                            tenantId,
                            reservationId,
                            resourceId,
                            payerId,
                            "USD",
                            108m,
                            IsBound: true
                        ),
                        SubtotalAmount: 100m,
                        DiscountAmount: 10m,
                        TaxAmount: 18m,
                        RoundingAdjustment: 0m,
                        Lines:
                        [
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Court rental",
                                CommercialSnapshotLineKind.Charge,
                                100m,
                                1
                            ),
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Member discount",
                                CommercialSnapshotLineKind.Discount,
                                -10m,
                                2
                            ),
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Configured tax",
                                CommercialSnapshotLineKind.Tax,
                                18m,
                                3
                            ),
                        ]
                    )
                )
            );

        CustomerInvoice? capturedInvoice = null;
        var capturedLines = new List<CustomerInvoiceLine>();
        await invoices.AddAsync(
            Arg.Do<CustomerInvoice>(item => capturedInvoice = item),
            Arg.Any<CancellationToken>()
        );
        await lines.AddAsync(
            Arg.Do<CustomerInvoiceLine>(item => capturedLines.Add(item)),
            Arg.Any<CancellationToken>()
        );

        var handler = new MaterializeReservationReceivableHandler(
            invoices,
            lines,
            unitOfWork,
            snapshots,
            Substitute.For<ILogger<MaterializeReservationReceivableHandler>>()
        );
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            resourceId,
            profileId,
            customerId,
            payerId
        );
        unitOfWork
            .HasConsumedEventAsync(
                @event.EventId,
                "finance.reservation-receivable.v1",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
            CancellationToken.None
        );

        capturedInvoice.Should().NotBeNull();
        capturedInvoice!.TenantId.Should().Be(tenantId);
        capturedInvoice.ReservationId.Should().Be(reservationId);
        capturedInvoice.PriceSnapshotId.Should().Be(snapshotId);
        capturedInvoice.FacilityResourceProfileId.Should().Be(profileId);
        capturedInvoice.TotalAmount.Should().Be(108m);
        capturedLines.Select(line => line.TotalAmount).Sum().Should().Be(108m);
        capturedLines.Select(line => line.PriceSnapshotLineId).Should().OnlyHaveUniqueItems();
        unitOfWork
            .Received(1)
            .RecordConsumedEvent(@event.EventId, "finance.reservation-receivable.v1");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReplayForSameReservationDoesNotReadOrWriteCommercialRows()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        invoices
            .GetByReservationIdForTenantAsync(tenantId, reservationId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ReservationId = reservationId,
                    PriceSnapshotId = snapshotId,
                    PayerContactId = Guid.NewGuid(),
                    SchedulableResourceId = Guid.NewGuid(),
                    FacilityResourceProfileId = Guid.NewGuid(),
                    InvoiceNumber = "INV-1",
                    CurrencyCode = "USD",
                    CustomerContactId = Guid.NewGuid(),
                }
            );
        var existing = await invoices.GetByReservationIdForTenantAsync(
            tenantId,
            reservationId,
            CancellationToken.None
        );
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            existing!.SchedulableResourceId!.Value,
            existing.FacilityResourceProfileId!.Value,
            existing.CustomerContactId,
            existing.PayerContactId
        );
        var handler = new MaterializeReservationReceivableHandler(
            invoices,
            lines,
            unitOfWork,
            snapshots,
            Substitute.For<ILogger<MaterializeReservationReceivableHandler>>()
        );
        unitOfWork
            .HasConsumedEventAsync(
                @event.EventId,
                "finance.reservation-receivable.v1",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
            CancellationToken.None
        );

        await snapshots
            .DidNotReceive()
            .GetConfirmedDetailAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        unitOfWork
            .Received(1)
            .RecordConsumedEvent(@event.EventId, "finance.reservation-receivable.v1");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConsumedEventReceiptSkipsBusinessWork()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        var @event = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        unitOfWork
            .HasConsumedEventAsync(
                @event.EventId,
                "finance.reservation-receivable.v1",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var handler = new MaterializeReservationReceivableHandler(
            invoices,
            lines,
            unitOfWork,
            snapshots,
            Substitute.For<ILogger<MaterializeReservationReceivableHandler>>()
        );

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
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
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        unitOfWork.DidNotReceive().RecordConsumedEvent(Arg.Any<Guid>(), Arg.Any<string>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
