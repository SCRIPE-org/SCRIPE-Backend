using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.EventHandlers;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Tests.Commands;

public sealed class FinanceOptionalSnapshotReaderTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _payerId = Guid.NewGuid();
    private readonly Guid _snapshotId = Guid.NewGuid();

    [Fact]
    public async Task IssueInvoice_WithoutCatalogPricingSnapshotReader_AllowsStandaloneInvoice()
    {
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var currentUser = BuildTenantUser();
        var ids = BuildIds();
        var contacts = BuildContacts();
        var scope = BuildTenantWideGuard(currentUser);
        var localizer = BuildLocalizer();
        invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        CustomerInvoice? captured = null;
        await invoices.AddAsync(
            Arg.Do<CustomerInvoice>(inv => captured = inv),
            Arg.Any<CancellationToken>()
        );

        var handler = new IssueCustomerInvoiceCommandHandler(
            invoices,
            lines,
            unitOfWork,
            currentUser,
            ids,
            contacts,
            scope,
            localizer,
            Substitute.For<ILogger<IssueCustomerInvoiceCommandHandler>>(),
            priceSnapshots: null
        );

        var result = await handler.Handle(
            new IssueCustomerInvoiceCommand(
                "customer",
                "payer",
                null,
                null,
                null,
                null,
                "USD",
                null,
                "Manual",
                "manual-ref-1",
                [
                    new FinanceInvoiceLineInput(
                        "Service fee",
                        InvoiceLineType.Charge,
                        1m,
                        50m,
                        0m,
                        0m
                    ),
                ]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TotalAmount.Should().Be(50m);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueInvoice_WithSnapshotId_WhenCatalogPricingReaderAbsent_FailsClosedWithNoWrites()
    {
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var currentUser = BuildTenantUser();
        var ids = BuildIds();
        var contacts = BuildContacts();
        var scope = BuildTenantWideGuard(currentUser);
        var localizer = BuildLocalizer();

        var handler = new IssueCustomerInvoiceCommandHandler(
            invoices,
            lines,
            unitOfWork,
            currentUser,
            ids,
            contacts,
            scope,
            localizer,
            Substitute.For<ILogger<IssueCustomerInvoiceCommandHandler>>(),
            priceSnapshots: null
        );

        var result = await handler.Handle(
            new IssueCustomerInvoiceCommand(
                "customer",
                "payer",
                null,
                "snapshot",
                null,
                null,
                "USD",
                null,
                "Manual",
                "snapshot-ref-1",
                [new FinanceInvoiceLineInput("Court fee", InvoiceLineType.Charge, 1m, 100m, 0m, 0m)]
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MaterializeReservationReceivable_WhenSnapshotReaderAbsent_ReturnsWithZeroDbWrites()
    {
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var handler = new MaterializeReservationReceivableHandler(
            invoices,
            lines,
            unitOfWork,
            Substitute.For<ILogger<MaterializeReservationReceivableHandler>>(),
            priceSnapshots: null
        );

        var @event = new ReservationCommercialSnapshotBoundEvent(
            _tenantId,
            Guid.NewGuid(),
            _snapshotId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            _customerId,
            _payerId,
            SettlementMode: CommercialSettlementMode.NativeFinance
        );

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(@event),
            CancellationToken.None
        );

        await unitOfWork
            .DidNotReceive()
            .HasConsumedEventAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ApplyReservationAdjustment_WhenSnapshotReaderAbsent_ReturnsWithZeroDbWrites()
    {
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var adjustments = Substitute.For<ICustomerInvoiceAdjustmentRepository>();
        var unitOfWork = Substitute.For<IFinanceUnitOfWork>();
        var handler = new ApplyReservationCommercialAdjustmentHandler(
            invoices,
            adjustments,
            unitOfWork,
            Substitute.For<ILogger<ApplyReservationCommercialAdjustmentHandler>>(),
            priceSnapshots: null
        );

        var @event = new ReservationCommercialSnapshotChangedEvent(
            _tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            _snapshotId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "RESCHEDULED",
            Guid.NewGuid()
        );

        await handler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotChangedEvent>(@event),
            CancellationToken.None
        );

        await adjustments
            .DidNotReceive()
            .GetByReplacementPriceSnapshotIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await adjustments
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoiceAdjustment>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private ICurrentUser BuildTenantUser()
    {
        var user = Substitute.For<ICurrentUser>();
        user.EffectiveTenantId.Returns(_tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission(Arg.Any<string>()).Returns(true);
        return user;
    }

    private IIdEncryptionService BuildIds()
    {
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        ids.TryDecrypt("customer").Returns(_customerId);
        ids.TryDecrypt("payer").Returns(_payerId);
        ids.TryDecrypt("snapshot").Returns(_snapshotId);
        return ids;
    }

    private IContactReader BuildContacts()
    {
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(_tenantId, _customerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(_customerId, _tenantId, "Customer")));
        contacts
            .GetByIdAsync(_tenantId, _payerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(_payerId, _tenantId, "Payer")));
        return contacts;
    }

    private FinanceOperationalScopeGuard BuildTenantWideGuard(ICurrentUser user)
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        return new FinanceOperationalScopeGuard(user, resolver);
    }

    private static ILocalizer BuildLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        return localizer;
    }
}
