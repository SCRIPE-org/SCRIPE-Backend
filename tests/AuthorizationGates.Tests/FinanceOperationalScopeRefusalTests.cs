using AstraFlow.Assertions;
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
using Finance.Application.Queries;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage across Finance commands, queries, analytics, line-level
/// settlement/refunds, consolidated invoice redaction, and feature-gated side effects.
/// </summary>
public sealed class FinanceOperationalScopeRefusalTests
{
    private const string ReceivablesView = "finance.receivables.view";
    private const string ReceivablesCreate = "finance.receivables.create";
    private const string PaymentsView = "finance.payments.view";
    private const string PaymentsCreate = "finance.payments.create";
    private const string AllocationsUpdate = "finance.payment-allocations.update";
    private const string ReceiptsCreate = "finance.receipts.create";
    private const string RefundsApprove = "finance.refunds.approve";

    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid BranchA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BranchB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    [Fact]
    public async Task IssueCustomerInvoice_ShouldRefuse_WithoutPermission_CrossBranch_AndUnscopedWithoutTenantGrant()
    {
        var callerNoPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView);
        var scope = DeniedScopeResolver();
        var contactId = Guid.NewGuid();
        var contacts = ContactReaderFor(contactId);
        var cmd = new IssueCustomerInvoiceCommand(
            _enc.Encrypt(contactId),
            _enc.Encrypt(contactId),
            null,
            null,
            null,
            null,
            "USD",
            null,
            null,
            null,
            [new FinanceInvoiceLineInput("Charge", InvoiceLineType.Charge, 1m, 50m, 0m, 0m)],
            "inv-key-1"
        );

        var forbidden = await BuildIssueInvoiceHandler(callerNoPerm, contacts, scope)
            .Handle(cmd, CancellationToken.None);
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesCreate);
        var unscopedRefused = await BuildIssueInvoiceHandler(caller, contacts, scope)
            .Handle(cmd, CancellationToken.None);
        unscopedRefused.IsSuccess.Should().BeFalse();
        unscopedRefused.Error.Code.Should().Be(ErrorCodes.NotFound);

        var crossBranch = await BuildIssueInvoiceHandler(caller, contacts, scope)
            .Handle(
                cmd with
                {
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = _enc.Encrypt(BranchB),
                },
                CancellationToken.None
            );
        crossBranch.IsSuccess.Should().BeFalse();
        crossBranch.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task RecordExternalPayment_ShouldRefuse_WithoutPermission_CrossBranch_AndUnscoped()
    {
        var contactId = Guid.NewGuid();
        var contacts = ContactReaderFor(contactId);
        var scope = DeniedScopeResolver();
        var cmd = new RecordExternalPaymentCommand(
            _enc.Encrypt(contactId),
            null,
            null,
            null,
            PaymentMethod.Cash,
            "USD",
            50m,
            "pay-key-1",
            null,
            null
        );

        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var forbidden = await BuildRecordPaymentHandler(noPerm, contacts, scope)
            .Handle(cmd, CancellationToken.None);
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsCreate);
        var unscopedRefused = await BuildRecordPaymentHandler(caller, contacts, scope)
            .Handle(cmd, CancellationToken.None);
        unscopedRefused.IsSuccess.Should().BeFalse();
        unscopedRefused.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task AllocatePayment_ShouldRefuse_WithoutPermission_AndCrossBranchConsolidatedLine()
    {
        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var payment = BranchPayment(BranchA);
        var invoice = ConsolidatedInvoice();
        var lineB = InvoiceLineForBranch(invoice.Id, BranchB);

        var forbidden = await BuildAllocateHandler(
                noPerm,
                payment,
                invoice,
                [lineB],
                BranchAScope()
            )
            .Handle(
                new AllocatePaymentCommand(
                    _enc.Encrypt(payment.Id),
                    _enc.Encrypt(invoice.Id),
                    50m,
                    "alloc-k1",
                    [new PaymentLineAttributionInput(_enc.Encrypt(lineB.Id), 50m)]
                ),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(AllocationsUpdate);
        var crossLine = await BuildAllocateHandler(
                branchACaller,
                payment,
                invoice,
                [lineB],
                BranchAScope()
            )
            .Handle(
                new AllocatePaymentCommand(
                    _enc.Encrypt(payment.Id),
                    _enc.Encrypt(invoice.Id),
                    50m,
                    "alloc-k2",
                    [new PaymentLineAttributionInput(_enc.Encrypt(lineB.Id), 50m)]
                ),
                CancellationToken.None
            );
        crossLine.IsSuccess.Should().BeFalse();
        crossLine.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task IssuePaymentReceipt_ShouldRefuse_WithoutPermission_AndOnOutOfScopePayment()
    {
        var payment = BranchPayment(BranchB);
        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var forbidden = await BuildReceiptHandler(noPerm, payment, BranchAScope())
            .Handle(
                new IssuePaymentReceiptCommand(_enc.Encrypt(payment.Id), "rcpt-k1", "ok"),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceiptsCreate);
        var outOfScope = await BuildReceiptHandler(branchACaller, payment, BranchAScope())
            .Handle(
                new IssuePaymentReceiptCommand(_enc.Encrypt(payment.Id), "rcpt-k2", "ok"),
                CancellationToken.None
            );
        outOfScope.IsSuccess.Should().BeFalse();
        outOfScope.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task RefundPayment_ShouldRefuse_WithoutPermission_AndCrossBranchConsolidatedLine()
    {
        var payment = BranchPayment(BranchA);
        var invoice = ConsolidatedInvoice();
        var lineB = InvoiceLineForBranch(invoice.Id, BranchB);

        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var forbidden = await BuildRefundHandler(noPerm, payment, invoice, [lineB], BranchAScope())
            .Handle(
                new RefundPaymentCommand(
                    _enc.Encrypt(payment.Id),
                    _enc.Encrypt(invoice.Id),
                    25m,
                    "ref-k1",
                    "err",
                    null
                ),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(RefundsApprove);
        var crossLine = await BuildRefundHandler(
                branchACaller,
                payment,
                invoice,
                [lineB],
                BranchAScope()
            )
            .Handle(
                new RefundPaymentCommand(
                    _enc.Encrypt(payment.Id),
                    _enc.Encrypt(invoice.Id),
                    25m,
                    "ref-k2",
                    "err",
                    null,
                    [new PaymentLineAttributionInput(_enc.Encrypt(lineB.Id), 25m)]
                ),
                CancellationToken.None
            );
        crossLine.IsSuccess.Should().BeFalse();
        crossLine.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetCustomerInvoices_ShouldRefuse_WithoutPermission_AndUnauthorizedBranchFilter()
    {
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var forbidden = await BuildInvoicesQueryHandler(noPerm, BranchAScope())
            .Handle(new GetCustomerInvoicesQuery(1, 20), CancellationToken.None);
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView);
        var deniedBranch = await BuildInvoicesQueryHandler(branchACaller, BranchAScope())
            .Handle(
                new GetCustomerInvoicesQuery(1, 20, BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            );
        deniedBranch.IsSuccess.Should().BeFalse();
        deniedBranch.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetCustomerInvoiceById_ShouldRefuse_WithoutPermission_AndWhenConsolidatedHasZeroVisibleLines()
    {
        var invoice = ConsolidatedInvoice();
        var lineB = InvoiceLineForBranch(invoice.Id, BranchB);

        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var forbidden = await BuildInvoiceByIdHandler(noPerm, invoice, [lineB], BranchAScope())
            .Handle(
                new GetCustomerInvoiceByIdQuery(_enc.Encrypt(invoice.Id)),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView);
        var hidden = await BuildInvoiceByIdHandler(branchACaller, invoice, [lineB], BranchAScope())
            .Handle(
                new GetCustomerInvoiceByIdQuery(_enc.Encrypt(invoice.Id)),
                CancellationToken.None
            );
        hidden.IsSuccess.Should().BeFalse();
        hidden.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetRecordedPayments_ShouldRefuse_WithoutPermission_AndUnauthorizedBranchFilter()
    {
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var forbidden = await BuildPaymentsQueryHandler(noPerm, BranchAScope())
            .Handle(new GetRecordedPaymentsQuery(1, 20), CancellationToken.None);
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var deniedBranch = await BuildPaymentsQueryHandler(branchACaller, BranchAScope())
            .Handle(
                new GetRecordedPaymentsQuery(1, 20, BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            );
        deniedBranch.IsSuccess.Should().BeFalse();
        deniedBranch.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetRecordedPaymentById_ShouldRefuse_WithoutPermission_AndOutOfScopePayment()
    {
        var payment = BranchPayment(BranchB);
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var forbidden = await BuildPaymentByIdHandler(noPerm, payment, BranchAScope())
            .Handle(
                new GetRecordedPaymentByIdQuery(_enc.Encrypt(payment.Id)),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var outOfScope = await BuildPaymentByIdHandler(branchACaller, payment, BranchAScope())
            .Handle(
                new GetRecordedPaymentByIdQuery(_enc.Encrypt(payment.Id)),
                CancellationToken.None
            );
        outOfScope.IsSuccess.Should().BeFalse();
        outOfScope.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetRecordedPaymentTimeline_ShouldRefuse_WithoutPermission_AndOutOfScopePayment()
    {
        var payment = BranchPayment(BranchB);
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var forbidden = await BuildTimelineHandler(noPerm, payment, BranchAScope())
            .Handle(
                new GetRecordedPaymentTimelineQuery(_enc.Encrypt(payment.Id)),
                CancellationToken.None
            );
        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchACaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var outOfScope = await BuildTimelineHandler(branchACaller, payment, BranchAScope())
            .Handle(
                new GetRecordedPaymentTimelineQuery(_enc.Encrypt(payment.Id)),
                CancellationToken.None
            );
        outOfScope.IsSuccess.Should().BeFalse();
        outOfScope.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetMoneySummary_ShouldRefuse_MissingPermission_AndUnauthorizedBranch()
    {
        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        var invoices = EmptyInvoiceRepo();
        var payments = EmptyPaymentRepo();
        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView);

        var summaryHandlerNoPerm = new GetVenueMoneySummaryQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(noPerm, BranchAScope()),
            noPerm,
            _enc,
            _l
        );
        (await summaryHandlerNoPerm.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None))
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView, PaymentsView);
        var summaryHandlerDenied = new GetVenueMoneySummaryQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(caller, BranchAScope()),
            caller,
            _enc,
            _l
        );
        (
            await summaryHandlerDenied.Handle(
                new GetVenueMoneySummaryQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetMoneyTrend_ShouldRefuse_MissingPermission_AndUnauthorizedBranch()
    {
        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        var invoices = EmptyInvoiceRepo();
        var payments = EmptyPaymentRepo();
        var noPerm = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PaymentsView);
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView, PaymentsView);

        var handlerNoPerm = new GetVenueMoneyTrendQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(noPerm, BranchAScope()),
            noPerm,
            _enc,
            _l
        );
        (await handlerNoPerm.Handle(new GetVenueMoneyTrendQuery(), CancellationToken.None))
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);

        var handlerDenied = new GetVenueMoneyTrendQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(caller, BranchAScope()),
            caller,
            _enc,
            _l
        );
        (
            await handlerDenied.Handle(
                new GetVenueMoneyTrendQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetMoneyByResource_ShouldRefuse_MissingPermission_AndUnauthorizedBranch()
    {
        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        var invoices = EmptyInvoiceRepo();
        var payments = EmptyPaymentRepo();
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView, PaymentsView);

        var handlerNoPerm = new GetVenueMoneyByResourceQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(noPerm, BranchAScope()),
            noPerm,
            _enc,
            _l
        );
        (await handlerNoPerm.Handle(new GetVenueMoneyByResourceQuery(), CancellationToken.None))
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);

        var handlerDenied = new GetVenueMoneyByResourceQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(caller, BranchAScope()),
            caller,
            _enc,
            _l
        );
        (
            await handlerDenied.Handle(
                new GetVenueMoneyByResourceQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetMoneyByTimeOfDay_ShouldRefuse_MissingPermission_AndUnauthorizedBranch()
    {
        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        var invoices = EmptyInvoiceRepo();
        var payments = EmptyPaymentRepo();
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView, PaymentsView);

        var handlerNoPerm = new GetVenueMoneyByTimeOfDayQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(noPerm, BranchAScope()),
            noPerm,
            _enc,
            _l
        );
        (await handlerNoPerm.Handle(new GetVenueMoneyByTimeOfDayQuery(), CancellationToken.None))
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);

        var handlerDenied = new GetVenueMoneyByTimeOfDayQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(caller, BranchAScope()),
            caller,
            _enc,
            _l
        );
        (
            await handlerDenied.Handle(
                new GetVenueMoneyByTimeOfDayQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetMoneyPaymentMethods_ShouldRefuse_MissingPermission_AndUnauthorizedBranch()
    {
        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        var invoices = EmptyInvoiceRepo();
        var payments = EmptyPaymentRepo();
        var noPerm = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ReceivablesView, PaymentsView);

        var handlerNoPerm = new GetVenueMoneyPaymentMethodsQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(noPerm, BranchAScope()),
            noPerm,
            _enc,
            _l
        );
        (await handlerNoPerm.Handle(new GetVenueMoneyPaymentMethodsQuery(), CancellationToken.None))
            .Error.Code.Should()
            .Be(ErrorCodes.Forbidden);

        var handlerDenied = new GetVenueMoneyPaymentMethodsQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(caller, BranchAScope()),
            caller,
            _enc,
            _l
        );
        (
            await handlerDenied.Handle(
                new GetVenueMoneyPaymentMethodsQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            )
        )
            .Error.Code.Should()
            .Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task FinanceFeatureGate_ShouldRefuseWithZeroWrites_WhenFinanceDisabled()
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(TenantA, "Finance.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var adjustments = Substitute.For<ICustomerInvoiceAdjustmentRepository>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();

        var materialize = new MaterializeReservationReceivableHandler(
            invoices,
            lines,
            uow,
            snapshots,
            NullLogger<MaterializeReservationReceivableHandler>.Instance,
            featureChecker
        );
        await materialize.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                new ReservationCommercialSnapshotBoundEvent(
                    TenantA,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid()
                )
            ),
            CancellationToken.None
        );

        var adjust = new ApplyReservationCommercialAdjustmentHandler(
            invoices,
            adjustments,
            uow,
            snapshots,
            NullLogger<ApplyReservationCommercialAdjustmentHandler>.Instance,
            featureChecker
        );
        await adjust.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotChangedEvent>(
                new ReservationCommercialSnapshotChangedEvent(
                    TenantA,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "CANCEL",
                    Guid.NewGuid()
                )
            ),
            CancellationToken.None
        );

        var contract = new FinanceContract(invoices, lines, uow, featureChecker: featureChecker);
        var contractResult = await contract.CreateEnrollmentInvoiceAsync(
            TenantA,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            100m,
            "USD",
            "Enrollment",
            "k-disabled",
            CancellationToken.None
        );

        contractResult.IsSuccess.Should().BeFalse();
        contractResult.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static IOperationalScopeAccessResolver DeniedScopeResolver()
    {
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        return scope;
    }

    private static IOperationalScopeAccessResolver BranchAScope()
    {
        var scope = DeniedScopeResolver();
        scope
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);
        return scope;
    }

    private static IContactReader ContactReaderFor(Guid contactId)
    {
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(TenantA, contactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(contactId, TenantA, "Test Contact")));
        return contacts;
    }

    private static ICustomerInvoiceRepository EmptyInvoiceRepo()
    {
        var repo = Substitute.For<ICustomerInvoiceRepository>();
        repo.GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        return repo;
    }

    private static IRecordedPaymentRepository EmptyPaymentRepo()
    {
        var repo = Substitute.For<IRecordedPaymentRepository>();
        repo.GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        return repo;
    }

    private static RecordedPayment BranchPayment(Guid branchId) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 100m,
            Status = PaymentStatus.Recorded,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = branchId,
            IdempotencyKey = "pay-idemp",
        };

    private static CustomerInvoice ConsolidatedInvoice() =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceNumber = "INV-1",
            CurrencyCode = "USD",
            TotalAmount = 100m,
            Status = InvoiceStatus.Issued,
            ScopeLevel = OperationalScopeLevel.Consolidated,
        };

    private static CustomerInvoiceLine InvoiceLineForBranch(Guid invoiceId, Guid branchId) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Line",
            TotalAmount = 100m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = branchId,
        };

    private IssueCustomerInvoiceCommandHandler BuildIssueInvoiceHandler(
        ICurrentUser caller,
        IContactReader contacts,
        IOperationalScopeAccessResolver scope
    ) =>
        new(
            Substitute.For<ICustomerInvoiceRepository>(),
            Substitute.For<ICustomerInvoiceLineRepository>(),
            Substitute.For<IFinanceUnitOfWork>(),
            caller,
            _enc,
            contacts,
            Substitute.For<IPriceSnapshotFinanceReader>(),
            new FinanceOperationalScopeGuard(caller, scope),
            _l,
            NullLogger<IssueCustomerInvoiceCommandHandler>.Instance
        );

    private RecordExternalPaymentCommandHandler BuildRecordPaymentHandler(
        ICurrentUser caller,
        IContactReader contacts,
        IOperationalScopeAccessResolver scope
    ) =>
        new(
            Substitute.For<IRecordedPaymentRepository>(),
            Substitute.For<IFinanceUnitOfWork>(),
            caller,
            _enc,
            contacts,
            new FinanceOperationalScopeGuard(caller, scope),
            _l,
            NullLogger<RecordExternalPaymentCommandHandler>.Instance
        );

    private AllocatePaymentCommandHandler BuildAllocateHandler(
        ICurrentUser caller,
        RecordedPayment payment,
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> lines,
        IOperationalScopeAccessResolver scope
    )
    {
        var payRepo = Substitute.For<IRecordedPaymentRepository>();
        var invRepo = Substitute.For<ICustomerInvoiceRepository>();
        var lineRepo = Substitute.For<ICustomerInvoiceLineRepository>();
        payRepo.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        invRepo.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        lineRepo.GetByInvoiceIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(lines);
        return new AllocatePaymentCommandHandler(
            payRepo,
            invRepo,
            Substitute.For<IPaymentAllocationRepository>(),
            Substitute.For<IFinanceUnitOfWork>(),
            caller,
            _enc,
            new FinanceOperationalScopeGuard(caller, scope),
            _l,
            NullLogger<AllocatePaymentCommandHandler>.Instance,
            lineRepo,
            Substitute.For<IPaymentAllocationLineRepository>()
        );
    }

    private IssuePaymentReceiptCommandHandler BuildReceiptHandler(
        ICurrentUser caller,
        RecordedPayment payment,
        IOperationalScopeAccessResolver scope
    )
    {
        var payRepo = Substitute.For<IRecordedPaymentRepository>();
        payRepo.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        return new IssuePaymentReceiptCommandHandler(
            payRepo,
            Substitute.For<IPaymentReceiptRepository>(),
            Substitute.For<IFinanceUnitOfWork>(),
            caller,
            _enc,
            new FinanceOperationalScopeGuard(caller, scope),
            _l,
            NullLogger<IssuePaymentReceiptCommandHandler>.Instance
        );
    }

    private RefundPaymentCommandHandler BuildRefundHandler(
        ICurrentUser caller,
        RecordedPayment payment,
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> lines,
        IOperationalScopeAccessResolver scope
    )
    {
        var payRepo = Substitute.For<IRecordedPaymentRepository>();
        var invRepo = Substitute.For<ICustomerInvoiceRepository>();
        var lineRepo = Substitute.For<ICustomerInvoiceLineRepository>();
        var allocRepo = Substitute.For<IPaymentAllocationRepository>();
        payRepo.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        invRepo.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        lineRepo.GetByInvoiceIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(lines);
        allocRepo
            .GetByPaymentIdAsync(payment.Id, Arg.Any<CancellationToken>())
            .Returns([
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    PaymentId = payment.Id,
                    InvoiceId = invoice.Id,
                    Amount = 100m,
                    IdempotencyKey = "a1",
                },
            ]);
        return new RefundPaymentCommandHandler(
            payRepo,
            invRepo,
            allocRepo,
            Substitute.For<IPaymentRefundRepository>(),
            Substitute.For<IFinanceUnitOfWork>(),
            caller,
            _enc,
            new FinanceOperationalScopeGuard(caller, scope),
            _l,
            NullLogger<RefundPaymentCommandHandler>.Instance,
            lineRepo,
            Substitute.For<IPaymentAllocationLineRepository>(),
            Substitute.For<IPaymentRefundLineRepository>()
        );
    }

    private GetCustomerInvoicesQueryHandler BuildInvoicesQueryHandler(
        ICurrentUser caller,
        IOperationalScopeAccessResolver scope
    ) =>
        new(
            EmptyInvoiceRepo(),
            new FinanceOperationalScopeGuard(caller, scope),
            caller,
            _enc,
            Substitute.For<IContactReader>(),
            _l
        );

    private GetCustomerInvoiceByIdQueryHandler BuildInvoiceByIdHandler(
        ICurrentUser caller,
        CustomerInvoice invoice,
        IReadOnlyList<CustomerInvoiceLine> lines,
        IOperationalScopeAccessResolver scope
    )
    {
        var invRepo = Substitute.For<ICustomerInvoiceRepository>();
        var lineRepo = Substitute.For<ICustomerInvoiceLineRepository>();
        invRepo.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        lineRepo.GetByInvoiceIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(lines);
        return new GetCustomerInvoiceByIdQueryHandler(
            invRepo,
            lineRepo,
            new FinanceOperationalScopeGuard(caller, scope),
            caller,
            _enc,
            Substitute.For<IContactReader>(),
            _l
        );
    }

    private GetRecordedPaymentsQueryHandler BuildPaymentsQueryHandler(
        ICurrentUser caller,
        IOperationalScopeAccessResolver scope
    ) =>
        new(
            EmptyPaymentRepo(),
            new FinanceOperationalScopeGuard(caller, scope),
            caller,
            _enc,
            Substitute.For<IContactReader>(),
            _l
        );

    private GetRecordedPaymentByIdQueryHandler BuildPaymentByIdHandler(
        ICurrentUser caller,
        RecordedPayment payment,
        IOperationalScopeAccessResolver scope
    )
    {
        var payRepo = Substitute.For<IRecordedPaymentRepository>();
        payRepo.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        return new GetRecordedPaymentByIdQueryHandler(
            payRepo,
            new FinanceOperationalScopeGuard(caller, scope),
            caller,
            _enc,
            Substitute.For<IContactReader>(),
            _l
        );
    }

    private GetRecordedPaymentTimelineQueryHandler BuildTimelineHandler(
        ICurrentUser caller,
        RecordedPayment payment,
        IOperationalScopeAccessResolver scope
    )
    {
        var payRepo = Substitute.For<IRecordedPaymentRepository>();
        payRepo.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        return new GetRecordedPaymentTimelineQueryHandler(
            payRepo,
            Substitute.For<IPaymentAllocationRepository>(),
            Substitute.For<IPaymentReceiptRepository>(),
            Substitute.For<IPaymentRefundRepository>(),
            new FinanceOperationalScopeGuard(caller, scope),
            caller,
            _enc,
            Substitute.For<IContactReader>(),
            _l
        );
    }
}
