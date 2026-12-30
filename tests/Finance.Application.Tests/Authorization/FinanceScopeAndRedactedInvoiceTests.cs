using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Finance.Application;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.EventHandlers;
using Finance.Application.Queries;
using Finance.Application.Services;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Infrastructure.Persistence;
using Finance.Infrastructure.Providers;
using Finance.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Finance.Application.Tests.Authorization;

/// <summary>
/// Verifies Finance operational scope isolation, redacted cross-branch consolidated invoice views,
/// line-level settlement/refund authorization, canonical provenance persistence, SQL query
/// translation across providers, and <c>Finance.Enabled</c> capability gating.
/// </summary>
public sealed class FinanceScopeAndRedactedInvoiceTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid BranchA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BranchB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SiteA = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid SiteB = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid DeptA = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid ProfileA = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid ResourceA = Guid.Parse("77777777-7777-7777-7777-777777777777");

    private readonly ILocalizer _l = CreateLocalizer();
    private readonly IIdEncryptionService _ids = CreateRoundTripIds();

    [Fact]
    public async Task OperationalScopeGuard_EnforcesConjunctiveCoordinatesAndClosesNullScopeBypass()
    {
        var user = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        var guard = new FinanceOperationalScopeGuard(user, resolver, profiles);

        // Unscoped records require explicit Tenant-wide grant.
        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var unscopedDenied = await guard.EnsureCanAccessScopeAsync(
            TenantA,
            null,
            null,
            null,
            null,
            null,
            CancellationToken.None
        );
        unscopedDenied.IsFailure.Should().BeTrue();
        unscopedDenied.Error.Code.Should().Be(ErrorCodes.NotFound);

        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var unscopedAllowed = await guard.EnsureCanAccessScopeAsync(
            TenantA,
            null,
            null,
            null,
            null,
            null,
            CancellationToken.None
        );
        unscopedAllowed.IsSuccess.Should().BeTrue();

        // Restricted caller with BranchA granted MUST still be refused when SiteB on same record is denied.
        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleSiteIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());

        var multiCoordDenied = await guard.EnsureCanAccessScopeAsync(
            TenantA,
            BranchA,
            SiteB,
            null,
            null,
            null,
            CancellationToken.None
        );
        multiCoordDenied.IsFailure.Should().BeTrue();
        multiCoordDenied.Error.Code.Should().Be(ErrorCodes.NotFound);

        // SchedulableResource fallback resolves OperationalScopeTarget.ResourceId using schedulableResourceId ?? profileId.
        var facilityA = Guid.NewGuid();
        profiles
            .GetByIdAsync(TenantA, ProfileA, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        ProfileA,
                        TenantA,
                        "Court A",
                        true,
                        true,
                        1,
                        facilityA,
                        SiteA
                    )
                )
            );
        resolver
            .CanAccessAsync(
                TenantA,
                Arg.Is<OperationalScopeTarget>(t =>
                    t != null
                    && t.SiteId == SiteA
                    && t.FacilityId == facilityA
                    && t.ResourceId == ResourceA
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var resourceAllowed = await guard.EnsureCanAccessScopeAsync(
            TenantA,
            null,
            null,
            null,
            ProfileA,
            ResourceA,
            CancellationToken.None
        );
        resourceAllowed.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task EntityExistenceChecker_EnforcesTenantSoftDeleteAndConsolidatedLineScope()
    {
        var user = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<IReadOnlyCollection<Guid>>().Where(b => b == BranchA).ToArray()
            );
        var guard = new FinanceOperationalScopeGuard(user, resolver);

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var payments = Substitute.For<IRecordedPaymentRepository>();
        var receipts = Substitute.For<IPaymentReceiptRepository>();
        var refunds = Substitute.For<IPaymentRefundRepository>();
        var refundLines = Substitute.For<IPaymentRefundLineRepository>();

        var consolidatedId = Guid.NewGuid();
        var branchBOnlyId = Guid.NewGuid();
        var deletedId = Guid.NewGuid();
        var receiptId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var refundId = Guid.NewGuid();

        invoices
            .GetByIdAsync(consolidatedId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = consolidatedId,
                    TenantId = TenantA,
                    InvoiceNumber = "INV-C",
                    CurrencyCode = "USD",
                    ScopeLevel = OperationalScopeLevel.Consolidated,
                }
            );
        lines
            .GetByInvoiceIdAsync(consolidatedId, Arg.Any<CancellationToken>())
            .Returns([
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    InvoiceId = consolidatedId,
                    Description = "Branch B",
                    TotalAmount = 100m,
                    BranchId = BranchB,
                },
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    InvoiceId = consolidatedId,
                    Description = "Branch A",
                    TotalAmount = 200m,
                    BranchId = BranchA,
                },
            ]);
        invoices
            .GetByIdAsync(branchBOnlyId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = branchBOnlyId,
                    TenantId = TenantA,
                    InvoiceNumber = "INV-B",
                    CurrencyCode = "USD",
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = BranchB,
                }
            );
        // Even if a stale child line on a non-consolidated invoice references BranchA, existence must deny.
        lines
            .GetByInvoiceIdAsync(branchBOnlyId, Arg.Any<CancellationToken>())
            .Returns([
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    InvoiceId = branchBOnlyId,
                    Description = "Stale Branch A",
                    TotalAmount = 50m,
                    BranchId = BranchA,
                },
            ]);
        invoices
            .GetByIdAsync(deletedId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = deletedId,
                    TenantId = TenantA,
                    InvoiceNumber = "INV-DEL",
                    CurrencyCode = "USD",
                    BranchId = BranchA,
                    IsDeleted = true,
                }
            );
        payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = TenantA,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    IdempotencyKey = "p1",
                    BranchId = BranchA,
                }
            );
        receipts
            .GetByIdAsync(receiptId, Arg.Any<CancellationToken>())
            .Returns(
                new PaymentReceipt
                {
                    Id = receiptId,
                    TenantId = TenantA,
                    ReceiptNumber = "RCT-1",
                    RecordedPaymentId = paymentId,
                    IdempotencyKey = "r1",
                }
            );
        refunds
            .GetByIdAsync(refundId, Arg.Any<CancellationToken>())
            .Returns(
                new PaymentRefund
                {
                    Id = refundId,
                    TenantId = TenantA,
                    RecordedPaymentId = paymentId,
                    CustomerInvoiceId = branchBOnlyId,
                    Reason = "correction",
                    IdempotencyKey = "rf1",
                }
            );

        var checker = new FinanceEntityExistenceChecker(
            invoices,
            lines,
            payments,
            receipts,
            refunds,
            refundLines,
            guard,
            user
        );

        checker.HandledKeys.Should().Contain(FinanceEntityTypeCatalog.CustomerInvoiceKey);
        checker.HandledKeys.Should().Contain(FinanceEntityTypeCatalog.RecordedPaymentKey);
        checker.HandledKeys.Should().Contain(FinanceEntityTypeCatalog.PaymentReceiptKey);
        checker.HandledKeys.Should().Contain(FinanceEntityTypeCatalog.PaymentRefundKey);

        (
            await checker.ExistsAsync(
                FinanceEntityTypeCatalog.CustomerInvoiceKey,
                consolidatedId,
                null
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                FinanceEntityTypeCatalog.CustomerInvoiceKey,
                branchBOnlyId,
                TenantA
            )
        )
            .Should()
            .BeFalse();
        (await checker.ExistsAsync(FinanceEntityTypeCatalog.CustomerInvoiceKey, deletedId, TenantA))
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                FinanceEntityTypeCatalog.CustomerInvoiceKey,
                consolidatedId,
                TenantB
            )
        )
            .Should()
            .BeFalse();
        (await checker.ExistsAsync(FinanceEntityTypeCatalog.PaymentReceiptKey, receiptId, TenantA))
            .Should()
            .BeTrue();
        (await checker.ExistsAsync(FinanceEntityTypeCatalog.PaymentRefundKey, refundId, TenantA))
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task GetCustomerInvoiceById_ConsolidatedInvoiceRedactsForeignBranchLinesWhilePreservingTotalConservation()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.receivables.view");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(TenantA, null, Arg.Any<CancellationToken>())
            .Returns(false);
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<IReadOnlyCollection<Guid>>().Where(b => b == BranchA).ToArray()
            );

        var invoiceId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var lineA = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Academy Branch A Fee",
            LineType = InvoiceLineType.Charge,
            Quantity = 1m,
            UnitAmount = 200m,
            TotalAmount = 200m,
            SortOrder = 1,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchA,
            AllocatedAmount = 50m,
        };
        var lineB1 = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Secret Branch B Line 1",
            LineType = InvoiceLineType.Charge,
            Quantity = 1m,
            UnitAmount = 180m,
            TotalAmount = 180m,
            SortOrder = 2,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchB,
            SourceEntityTypeKey = "venue.reservation",
            SourceEntityId = Guid.NewGuid(),
        };
        var lineB2 = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Secret Branch B Line 2",
            LineType = InvoiceLineType.Charge,
            Quantity = 1m,
            UnitAmount = 120m,
            TotalAmount = 120m,
            SortOrder = 3,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchB,
        };

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var contacts = Substitute.For<IContactReader>();
        invoices
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = invoiceId,
                    TenantId = TenantA,
                    InvoiceNumber = "INV-CONS-1",
                    Status = InvoiceStatus.Issued,
                    CustomerContactId = customerId,
                    PayerContactId = payerId,
                    ScopeLevel = OperationalScopeLevel.Consolidated,
                    CurrencyCode = "USD",
                    SubtotalAmount = 500m,
                    TotalAmount = 500m,
                    IssuedAtUtc = DateTime.UtcNow,
                }
            );
        lines
            .GetByInvoiceIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns([lineA, lineB1, lineB2]);
        contacts
            .GetDisplayNamesByIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [payerId] = "Consolidated Payer" });

        var handler = new GetCustomerInvoiceByIdQueryHandler(
            invoices,
            lines,
            new FinanceOperationalScopeGuard(user, resolver),
            user,
            _ids,
            contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoiceByIdQuery(_ids.Encrypt(invoiceId)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.HasRedactedLines.Should().BeTrue();
        result.Value.RedactedLinesCount.Should().Be(2);
        result.Value.RedactedLinesAmount.Should().Be(300m);
        result.Value.Lines.Count.Should().Be(2);

        var visibleLine = result.Value.Lines.Single(l => !l.IsRedacted);
        visibleLine.Id.Should().Be(_ids.Encrypt(lineA.Id));
        visibleLine.AllocatedAmount.Should().Be(50m);
        visibleLine.OutstandingAmount.Should().Be(150m);

        var redacted = result.Value.Lines.Single(l => l.IsRedacted);
        redacted.Id.Should().Be("redacted");
        redacted.Description.Should().Be("Other branches (restricted)");
        redacted.TotalAmount.Should().Be(300m);
        redacted.BranchId.Should().BeNull();
        redacted.SourceEntityTypeKey.Should().BeNull();
        redacted.SourceEntityId.Should().BeNull();

        (visibleLine.TotalAmount + result.Value.RedactedLinesAmount)
            .Should()
            .Be(result.Value.TotalAmount);
    }

    [Fact]
    public async Task AllocateAndRefundPayment_EnforceLineLevelBranchScopeAndReplayMatching()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.payment-allocations.update", "finance.refunds.approve");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<IReadOnlyCollection<Guid>>().Where(b => b == BranchA).ToArray()
            );
        var guard = new FinanceOperationalScopeGuard(user, resolver);

        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var lineA = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Branch A Line",
            TotalAmount = 200m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchA,
        };
        var lineB = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Branch B Line",
            TotalAmount = 300m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchB,
        };
        var payment = new RecordedPayment
        {
            Id = paymentId,
            TenantId = TenantA,
            PaymentNumber = "PAY-10",
            CurrencyCode = "USD",
            Amount = 500m,
            AllocatedAmount = 0m,
            Status = PaymentStatus.Recorded,
            BranchId = BranchA,
            ScopeLevel = OperationalScopeLevel.Branch,
            IdempotencyKey = "pay-10",
        };
        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = TenantA,
            InvoiceNumber = "INV-10",
            CurrencyCode = "USD",
            TotalAmount = 500m,
            Status = InvoiceStatus.Issued,
            ScopeLevel = OperationalScopeLevel.Consolidated,
        };

        var payments = Substitute.For<IRecordedPaymentRepository>();
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var allocations = Substitute.For<IPaymentAllocationRepository>();
        var invoiceLines = Substitute.For<ICustomerInvoiceLineRepository>();
        var allocLines = Substitute.For<IPaymentAllocationLineRepository>();
        var refunds = Substitute.For<IPaymentRefundRepository>();
        var refundLines = Substitute.For<IPaymentRefundLineRepository>();
        var uow = Substitute.For<IFinanceUnitOfWork>();

        payments.GetByIdAsync(paymentId, Arg.Any<CancellationToken>()).Returns(payment);
        invoices.GetByIdAsync(invoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        invoiceLines
            .GetByInvoiceIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns([lineA, lineB]);

        var allocateHandler = new AllocatePaymentCommandHandler(
            payments,
            invoices,
            allocations,
            uow,
            user,
            _ids,
            guard,
            _l,
            NullLogger<AllocatePaymentCommandHandler>.Instance,
            invoiceLines,
            allocLines
        );

        // Refused when attributing to Branch B line on a consolidated invoice.
        var deniedAlloc = await allocateHandler.Handle(
            new AllocatePaymentCommand(
                _ids.Encrypt(paymentId),
                _ids.Encrypt(invoiceId),
                100m,
                "alloc-b",
                [new PaymentLineAttributionInput(_ids.Encrypt(lineB.Id), 100m)]
            ),
            CancellationToken.None
        );
        deniedAlloc.IsFailure.Should().BeTrue();
        deniedAlloc.Error.Code.Should().Be(ErrorCodes.NotFound);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        // Allowed when attributing to Branch A line; updates line balance and persists PaymentAllocationLine.
        PaymentAllocation? capturedAllocation = null;
        await allocations.AddAsync(
            Arg.Do<PaymentAllocation>(a => capturedAllocation = a),
            Arg.Any<CancellationToken>()
        );
        var okAlloc = await allocateHandler.Handle(
            new AllocatePaymentCommand(
                _ids.Encrypt(paymentId),
                _ids.Encrypt(invoiceId),
                120m,
                "alloc-a",
                [new PaymentLineAttributionInput(_ids.Encrypt(lineA.Id), 120m)]
            ),
            CancellationToken.None
        );
        okAlloc.IsSuccess.Should().BeTrue();
        okAlloc.Value.LineAllocations.Should().NotBeNull();
        okAlloc.Value.LineAllocations!.Count.Should().Be(1);
        lineA.AllocatedAmount.Should().Be(120m);
        invoiceLines.Received(1).Update(lineA);
        await allocLines
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentAllocationLine>(x =>
                    x.CustomerInvoiceLineId == lineA.Id && x.Amount == 120m && x.BranchId == BranchA
                ),
                Arg.Any<CancellationToken>()
            );

        // Replay with mismatched line attribution must fail with OperationConflict.
        allocations
            .GetByIdempotencyKeyAsync("alloc-a", Arg.Any<CancellationToken>())
            .Returns(capturedAllocation);
        allocLines
            .GetByAllocationIdAsync(capturedAllocation!.Id, Arg.Any<CancellationToken>())
            .Returns([
                new PaymentAllocationLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    PaymentAllocationId = capturedAllocation.Id,
                    CustomerInvoiceLineId = lineA.Id,
                    Amount = 120m,
                    BranchId = BranchA,
                },
            ]);
        // Set lineB accessible only for testing replay mismatch detection cleanly.
        var otherLineId = Guid.NewGuid();
        var lineA2 = new CustomerInvoiceLine
        {
            Id = otherLineId,
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Second Branch A Line",
            TotalAmount = 150m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchA,
        };
        invoiceLines
            .GetByInvoiceIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns([lineA, lineA2, lineB]);
        var mismatchReplay = await allocateHandler.Handle(
            new AllocatePaymentCommand(
                _ids.Encrypt(paymentId),
                _ids.Encrypt(invoiceId),
                120m,
                "alloc-a",
                [new PaymentLineAttributionInput(_ids.Encrypt(otherLineId), 120m)]
            ),
            CancellationToken.None
        );
        mismatchReplay.IsFailure.Should().BeTrue();
        mismatchReplay.Error.Code.Should().Be(ErrorCodes.OperationConflict);

        // Refunding Branch A line succeeds and updates RefundedAmount + PaymentRefundLine.
        allocations
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(120m);
        allocations
            .GetByPaymentIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns([capturedAllocation]);
        refunds.GetByRecordedPaymentIdAsync(paymentId, Arg.Any<CancellationToken>()).Returns([]);

        var refundHandler = new RefundPaymentCommandHandler(
            payments,
            invoices,
            allocations,
            refunds,
            uow,
            user,
            _ids,
            guard,
            _l,
            NullLogger<RefundPaymentCommandHandler>.Instance,
            invoiceLines,
            allocLines,
            refundLines
        );
        var okRefund = await refundHandler.Handle(
            new RefundPaymentCommand(
                _ids.Encrypt(paymentId),
                _ids.Encrypt(invoiceId),
                50m,
                "refund-a",
                "partial refund",
                null,
                [new PaymentLineAttributionInput(_ids.Encrypt(lineA.Id), 50m)]
            ),
            CancellationToken.None
        );
        okRefund.IsSuccess.Should().BeTrue();
        okRefund.Value.LineRefunds!.Count.Should().Be(1);
        lineA.RefundedAmount.Should().Be(50m);
        await refundLines
            .Received(1)
            .AddAsync(
                Arg.Is<PaymentRefundLine>(x =>
                    x.CustomerInvoiceLineId == lineA.Id && x.Amount == 50m && x.BranchId == BranchA
                ),
                Arg.Any<CancellationToken>()
            );

        // Even if caller holds BranchB access and legacy unsplit ledger has no allocation lines,
        // a BranchA payment cannot refund a BranchB line (payment-vs-line scope mismatch).
        resolver
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        lineB.AllocatedAmount = 100m;
        allocLines
            .GetByAllocationIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<PaymentAllocationLine>());
        var mismatchedRefund = await refundHandler.Handle(
            new RefundPaymentCommand(
                _ids.Encrypt(paymentId),
                _ids.Encrypt(invoiceId),
                20m,
                "refund-mismatch",
                "wrong branch line",
                null,
                [new PaymentLineAttributionInput(_ids.Encrypt(lineB.Id), 20m)]
            ),
            CancellationToken.None
        );
        mismatchedRefund.IsFailure.Should().BeTrue();
        mismatchedRefund.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task IssueInvoiceAndRecordPayment_ValidateSourceEntityProvenanceAndPersistScopeCoordinates()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.receivables.create", "finance.payments.create");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleSiteIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([SiteA]);

        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        entityTypes.IsRegistered("unknown.entity").Returns(false);
        entityTypes.IsRegistered("academy.enrollment").Returns(true);

        var contactId = Guid.NewGuid();
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(TenantA, contactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(contactId, TenantA, "Member")));

        var branches = Substitute.For<IBranchReader>();
        branches
            .GetByIdAsync(TenantA, BranchA, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BranchSummary(BranchA, TenantA, "Main", "MAIN", true)));
        var sites = Substitute.For<ISiteReader>();
        sites
            .GetByIdAsync(TenantA, SiteA, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new SiteSummary(SiteA, TenantA, "Site A", null)));
        var depts = Substitute.For<IDepartmentReader>();
        depts
            .GetByIdAsync(TenantA, DeptA, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new DepartmentSummary(DeptA, TenantA, "Academy Dept", BranchA, true, "ACAD")
                )
            );
        var guard = new FinanceOperationalScopeGuard(user, resolver, profiles: null, depts);

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        CustomerInvoice? savedInvoice = null;
        var savedLines = new List<CustomerInvoiceLine>();
        await invoices.AddAsync(
            Arg.Do<CustomerInvoice>(i => savedInvoice = i),
            Arg.Any<CancellationToken>()
        );
        await lines.AddAsync(
            Arg.Do<CustomerInvoiceLine>(l => savedLines.Add(l)),
            Arg.Any<CancellationToken>()
        );

        var invoiceHandler = new IssueCustomerInvoiceCommandHandler(
            invoices,
            lines,
            uow,
            user,
            _ids,
            contacts,
            snapshots,
            guard,
            _l,
            NullLogger<IssueCustomerInvoiceCommandHandler>.Instance,
            entityTypes,
            branches,
            sites,
            depts
        );

        var enrollmentId = Guid.NewGuid();
        var badProvenance = await invoiceHandler.Handle(
            new IssueCustomerInvoiceCommand(
                _ids.Encrypt(contactId),
                _ids.Encrypt(contactId),
                null,
                null,
                null,
                null,
                "USD",
                null,
                "Academy",
                "ref-bad",
                [new FinanceInvoiceLineInput("Fee", InvoiceLineType.Charge, 1m, 100m, 0m, 0m)],
                "k-bad",
                OperationalScopeLevel.Branch,
                _ids.Encrypt(BranchA),
                _ids.Encrypt(SiteA),
                _ids.Encrypt(DeptA),
                "unknown.entity",
                _ids.Encrypt(enrollmentId)
            ),
            CancellationToken.None
        );
        badProvenance.IsFailure.Should().BeTrue();
        badProvenance.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);

        var goodInvoice = await invoiceHandler.Handle(
            new IssueCustomerInvoiceCommand(
                _ids.Encrypt(contactId),
                _ids.Encrypt(contactId),
                null,
                null,
                null,
                null,
                "USD",
                null,
                "Academy",
                "ref-good",
                [
                    new FinanceInvoiceLineInput(
                        "Enrollment Fee",
                        InvoiceLineType.Charge,
                        1m,
                        100m,
                        0m,
                        0m
                    ),
                ],
                "k-good",
                OperationalScopeLevel.Branch,
                _ids.Encrypt(BranchA),
                _ids.Encrypt(SiteA),
                _ids.Encrypt(DeptA),
                "academy.enrollment",
                _ids.Encrypt(enrollmentId)
            ),
            CancellationToken.None
        );
        goodInvoice.IsSuccess.Should().BeTrue();
        savedInvoice.Should().NotBeNull();
        savedInvoice!.BranchId.Should().Be(BranchA);
        savedInvoice.SiteId.Should().Be(SiteA);
        savedInvoice.DepartmentId.Should().Be(DeptA);
        savedInvoice.SourceEntityTypeKey.Should().Be("academy.enrollment");
        savedInvoice.SourceEntityId.Should().Be(enrollmentId);
        savedLines.Single().BranchId.Should().Be(BranchA);
        savedLines.Single().SourceEntityTypeKey.Should().Be("academy.enrollment");

        var payments = Substitute.For<IRecordedPaymentRepository>();
        payments
            .PaymentNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        RecordedPayment? savedPayment = null;
        await payments.AddAsync(
            Arg.Do<RecordedPayment>(p => savedPayment = p),
            Arg.Any<CancellationToken>()
        );
        var paymentHandler = new RecordExternalPaymentCommandHandler(
            payments,
            uow,
            user,
            _ids,
            contacts,
            guard,
            _l,
            NullLogger<RecordExternalPaymentCommandHandler>.Instance,
            entityTypes,
            branches,
            sites,
            depts
        );
        var goodPay = await paymentHandler.Handle(
            new RecordExternalPaymentCommand(
                _ids.Encrypt(contactId),
                null,
                null,
                null,
                PaymentMethod.Card,
                "USD",
                100m,
                "pay-prov",
                "EXT-1",
                "desk",
                OperationalScopeLevel.Branch,
                _ids.Encrypt(BranchA),
                _ids.Encrypt(SiteA),
                _ids.Encrypt(DeptA),
                "academy.enrollment",
                _ids.Encrypt(enrollmentId)
            ),
            CancellationToken.None
        );
        goodPay.IsSuccess.Should().BeTrue();
        savedPayment!.BranchId.Should().Be(BranchA);
        savedPayment.SourceEntityTypeKey.Should().Be("academy.enrollment");
        savedPayment.SourceEntityId.Should().Be(enrollmentId);
    }

    [Fact]
    public async Task AnalyticsHandlers_UnionScopeCandidatesAndRejectTamperedEncryptedIds()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.receivables.view", "finance.payments.view");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<IReadOnlyCollection<Guid>>().Where(b => b == BranchA).ToArray()
            );

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var payments = Substitute.For<IRecordedPaymentRepository>();
        invoices
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([BranchA], [], [], []));
        payments
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([BranchB], [], [], []));

        var analytics = Substitute.For<IFinanceAnalyticsRepository>();
        FinanceScopeQueryFilter? capturedFilter = null;
        analytics
            .GetScopedSummaryAsync(
                TenantA,
                null,
                null,
                null,
                null,
                Arg.Do<FinanceScopeQueryFilter>(f => capturedFilter = f),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        var handler = new GetVenueMoneySummaryQueryHandler(
            analytics,
            invoices,
            payments,
            new FinanceOperationalScopeGuard(user, resolver),
            user,
            _ids,
            _l
        );

        var tampered = await handler.Handle(
            new GetVenueMoneySummaryQuery(SchedulableResourceId: "not-encrypted-guid"),
            CancellationToken.None
        );
        tampered.IsFailure.Should().BeTrue();
        tampered.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        var ok = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        capturedFilter.Should().NotBeNull();
        capturedFilter!.IsTenantWide.Should().BeFalse();
        capturedFilter.AllowedBranchIds.Should().Contain(BranchA);
        capturedFilter.AllowedBranchIds.Should().NotContain(BranchB);
    }

    [Fact]
    public async Task FeatureGatesAndSettlementMode_SkipAllWritesWhenFinanceDisabledOrNonNative()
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
        var boundEvent = new ReservationCommercialSnapshotBoundEvent(
            TenantA,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ResourceA,
            ProfileA,
            Guid.NewGuid(),
            Guid.NewGuid(),
            BranchA,
            SiteA,
            DeptA,
            CommercialSettlementMode.NativeFinance
        );
        await materialize.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(boundEvent),
            CancellationToken.None
        );
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        // Non-native settlement mode also skips receivable materialization even when Finance.Enabled is true.
        featureChecker
            .IsEnabledAsync(TenantA, "Finance.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        await materialize.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(
                boundEvent with
                {
                    SettlementMode = CommercialSettlementMode.ExternalSettlement,
                }
            ),
            CancellationToken.None
        );
        await invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());

        // NativeFinance propagates OrgCore scope & canonical provenance onto invoice and lines.
        snapshots
            .GetConfirmedDetailAsync(
                TenantA,
                boundEvent.PriceSnapshotId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ConfirmedPriceSnapshotDetail(
                        new ConfirmedPriceSnapshotSummary(
                            boundEvent.PriceSnapshotId,
                            TenantA,
                            boundEvent.ReservationId,
                            ResourceA,
                            boundEvent.PayerContactId,
                            "USD",
                            100m,
                            IsBound: true,
                            FacilityResourceProfileId: ProfileA,
                            BranchId: BranchA,
                            SiteId: SiteA,
                            DepartmentId: DeptA
                        ),
                        100m,
                        0m,
                        0m,
                        0m,
                        [
                            new ConfirmedPriceSnapshotLine(
                                Guid.NewGuid(),
                                "Court",
                                CommercialSnapshotLineKind.Charge,
                                100m,
                                1
                            ),
                        ]
                    )
                )
            );
        invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        CustomerInvoice? materialized = null;
        await invoices.AddAsync(
            Arg.Do<CustomerInvoice>(i => materialized = i),
            Arg.Any<CancellationToken>()
        );
        await materialize.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotBoundEvent>(boundEvent),
            CancellationToken.None
        );
        materialized.Should().NotBeNull();
        materialized!.BranchId.Should().Be(BranchA);
        materialized.SiteId.Should().Be(SiteA);
        materialized.DepartmentId.Should().Be(DeptA);
        materialized.SourceEntityTypeKey.Should().Be("venue.reservation");
        materialized.SourceEntityId.Should().Be(boundEvent.ReservationId);

        // Adjustment handler and FinanceContract refuse / skip writes when Finance.Enabled is false.
        featureChecker
            .IsEnabledAsync(TenantA, "Finance.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);
        var adjustHandler = new ApplyReservationCommercialAdjustmentHandler(
            invoices,
            adjustments,
            uow,
            snapshots,
            NullLogger<ApplyReservationCommercialAdjustmentHandler>.Instance,
            featureChecker
        );
        await adjustHandler.Handle(
            new DomainEventNotification<ReservationCommercialSnapshotChangedEvent>(
                new ReservationCommercialSnapshotChangedEvent(
                    TenantA,
                    boundEvent.ReservationId,
                    boundEvent.PriceSnapshotId,
                    Guid.NewGuid(),
                    ResourceA,
                    ProfileA,
                    "RESCHEDULE",
                    Guid.NewGuid()
                )
            ),
            CancellationToken.None
        );
        await adjustments
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoiceAdjustment>(), Arg.Any<CancellationToken>());

        var contract = new FinanceContract(invoices, lines, uow, featureChecker: featureChecker);
        var disabledContract = await contract.CreateEnrollmentInvoiceAsync(
            TenantA,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            150m,
            "USD",
            "Program",
            "enroll-disabled",
            CancellationToken.None
        );
        disabledContract.IsFailure.Should().BeTrue();
        disabledContract.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);

        var disabledLookup = await contract.GetInvoiceByReferenceAsync(
            TenantA,
            "INV-1",
            CancellationToken.None
        );
        disabledLookup.IsFailure.Should().BeTrue();
        disabledLookup.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
    }

    [Fact]
    public void FinanceMenuProviderAndDbModel_ExposeSovereignWorkspaceAndLineSettlementEntities()
    {
        var provider = new FinanceMenuProvider();
        provider.Workspace.Key.Should().Be("finance");
        provider.Workspace.HomeRoute.Should().Be("/finance");
        provider.Workspace.FeatureFlag.Should().Be("Finance.Enabled");
        provider.Workspace.SortOrder.Should().Be(32);

        var routes = provider
            .GetMenuItems()
            .SelectMany(g =>
                g.Children
                ?? Array.Empty<Core.Application.Abstractions.Seeding.MenuItemDefinition>()
            )
            .Select(m => m.Route)
            .ToArray();
        routes.Should().Contain("/finance");
        routes.Should().Contain("/finance/receivables");
        routes.Should().Contain("/finance/payments");

        var options = new DbContextOptionsBuilder<PostgreSqlFinanceDbContext>()
            .UseNpgsql("Host=localhost;Database=scripe_test;Username=u;Password=p")
            .Options;
        using var db = new PostgreSqlFinanceDbContext(options, new DatabaseOptions());
        db.Model.FindEntityType(typeof(PaymentAllocationLine)).Should().NotBeNull();
        db.Model.FindEntityType(typeof(PaymentRefundLine)).Should().NotBeNull();
        var lineEntity = db.Model.FindEntityType(typeof(CustomerInvoiceLine));
        lineEntity.Should().NotBeNull();
        if (lineEntity is not null)
        {
            lineEntity.FindProperty(nameof(CustomerInvoiceLine.BranchId)).Should().NotBeNull();
            lineEntity
                .FindProperty(nameof(CustomerInvoiceLine.AllocatedAmount))
                .Should()
                .NotBeNull();
            lineEntity
                .FindProperty(nameof(CustomerInvoiceLine.RefundedAmount))
                .Should()
                .NotBeNull();
        }
    }

    [Fact]
    public async Task IssueConsolidatedInvoice_RejectsUnauthorizedHeaderCoords_AndDetectsLineMismatchOnIdempotencyReplay()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.receivables.create");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var contactId = Guid.NewGuid();
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(TenantA, contactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(contactId, TenantA, "Member")));
        var branches = Substitute.For<IBranchReader>();
        branches
            .GetByIdAsync(TenantA, BranchA, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BranchSummary(BranchA, TenantA, "A", "A", true)));
        branches
            .GetByIdAsync(TenantA, BranchB, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new BranchSummary(BranchB, TenantA, "B", "B", true)));

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var lines = Substitute.For<ICustomerInvoiceLineRepository>();
        var uow = Substitute.For<IFinanceUnitOfWork>();
        var snapshots = Substitute.For<IPriceSnapshotFinanceReader>();
        invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new IssueCustomerInvoiceCommandHandler(
            invoices,
            lines,
            uow,
            user,
            _ids,
            contacts,
            snapshots,
            new FinanceOperationalScopeGuard(user, resolver),
            _l,
            NullLogger<IssueCustomerInvoiceCommandHandler>.Instance,
            branches: branches
        );

        // Unauthorized header BranchB on Consolidated invoice must fail closed even when line is BranchA.
        var badHeader = await handler.Handle(
            new IssueCustomerInvoiceCommand(
                _ids.Encrypt(contactId),
                _ids.Encrypt(contactId),
                null,
                null,
                null,
                null,
                "USD",
                null,
                "Consolidator",
                null,
                [
                    new FinanceInvoiceLineInput(
                        "Branch A Fee",
                        InvoiceLineType.Charge,
                        1m,
                        100m,
                        0m,
                        0m,
                        BranchId: _ids.Encrypt(BranchA)
                    ),
                ],
                "k-cons-1",
                OperationalScopeLevel.Consolidated,
                BranchId: _ids.Encrypt(BranchB)
            ),
            CancellationToken.None
        );
        badHeader.IsFailure.Should().BeTrue();
        badHeader.Error.Code.Should().Be(ErrorCodes.NotFound);

        // Branch B replaying Branch A's consolidated idempotency key with same total on Branch B must conflict.
        var existingInvId = Guid.NewGuid();
        var existingInv = new CustomerInvoice
        {
            Id = existingInvId,
            TenantId = TenantA,
            InvoiceNumber = "INV-C1",
            CustomerContactId = contactId,
            PayerContactId = contactId,
            CurrencyCode = "USD",
            TotalAmount = 100m,
            ScopeLevel = OperationalScopeLevel.Consolidated,
            SourceReference = "k-cons-2",
        };
        invoices
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<CustomerInvoice, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([existingInv]);
        lines
            .GetByInvoiceIdAsync(existingInvId, Arg.Any<CancellationToken>())
            .Returns([
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    InvoiceId = existingInvId,
                    Description = "Shared Item",
                    LineType = InvoiceLineType.Charge,
                    TotalAmount = 100m,
                    SortOrder = 1,
                    BranchId = BranchA,
                },
            ]);
        resolver
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var crossBranchReplay = await handler.Handle(
            new IssueCustomerInvoiceCommand(
                _ids.Encrypt(contactId),
                _ids.Encrypt(contactId),
                null,
                null,
                null,
                null,
                "USD",
                null,
                "Consolidator",
                null,
                [
                    new FinanceInvoiceLineInput(
                        "Shared Item",
                        InvoiceLineType.Charge,
                        1m,
                        100m,
                        0m,
                        0m,
                        BranchId: _ids.Encrypt(BranchB)
                    ),
                ],
                "k-cons-2",
                OperationalScopeLevel.Consolidated
            ),
            CancellationToken.None
        );
        crossBranchReplay.IsFailure.Should().BeTrue();
        crossBranchReplay.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task GetCustomerInvoices_MasksUnauthorizedConsolidatedHeaderMetadataInList()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.receivables.view");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        resolver
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var payerId = Guid.NewGuid();
        var consolidated = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceNumber = "INV-CONS-LIST",
            Status = InvoiceStatus.Issued,
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = payerId,
            ReservationId = Guid.NewGuid(),
            SchedulableResourceId = ResourceA,
            FacilityResourceProfileId = ProfileA,
            ScopeLevel = OperationalScopeLevel.Consolidated,
            BranchId = BranchB,
            SiteId = SiteB,
            DepartmentId = DeptA,
            SourceEntityTypeKey = "venue.reservation",
            SourceEntityId = Guid.NewGuid(),
            CurrencyCode = "USD",
            TotalAmount = 400m,
            IssuedAtUtc = DateTime.UtcNow,
        };

        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        invoices
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([BranchB], [], [], []));
        invoices
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<FinanceScopeQueryFilter>(),
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<CustomerInvoice>)[consolidated], 1));

        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetDisplayNamesByIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [payerId] = "Group Payer" });

        var handler = new GetCustomerInvoicesQueryHandler(
            invoices,
            new FinanceOperationalScopeGuard(user, resolver),
            user,
            _ids,
            contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Single();
        item.ReservationId.Should().BeNull();
        item.SchedulableResourceId.Should().BeNull();
        item.BranchId.Should().BeNull();
        item.SiteId.Should().BeNull();
        item.DepartmentId.Should().BeNull();
        item.SourceEntityTypeKey.Should().BeNull();
        item.SourceEntityId.Should().BeNull();
    }

    [Fact]
    public async Task OperationalScopeGuard_PreservesFilterProfileIdForTenantWideAndScopedCallers()
    {
        var user = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var guard = new FinanceOperationalScopeGuard(user, resolver);

        var tenantFilter = await guard.ResolveAccessibleScopeAsync(
            TenantA,
            new FinanceScopeCandidates([], [], [], []),
            filterProfileId: ProfileA,
            ct: CancellationToken.None
        );
        tenantFilter.IsSuccess.Should().BeTrue();
        tenantFilter.Value.IsTenantWide.Should().BeTrue();
        tenantFilter.Value.FilterProfileId.Should().Be(ProfileA);
    }

    [Fact]
    public async Task AutoAllocationAndAutoRefund_EnforcePaymentLineScopeAndPairLineLedgerBounds()
    {
        var user = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("finance.payment-allocations.update", "finance.refunds.approve");
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(TenantA, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        resolver
            .CanAccessBranchAsync(TenantA, Arg.Any<Guid>(), ct: Arg.Any<CancellationToken>())
            .Returns(true);
        var guard = new FinanceOperationalScopeGuard(user, resolver);

        var payment1Id = Guid.NewGuid();
        var payment2Id = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var line1 = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Line 1 Branch A",
            TotalAmount = 30m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchA,
        };
        var line2 = new CustomerInvoiceLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            InvoiceId = invoiceId,
            Description = "Line 2 Branch B",
            TotalAmount = 100m,
            ScopeLevel = OperationalScopeLevel.Branch,
            BranchId = BranchB,
        };
        var paymentA = new RecordedPayment
        {
            Id = payment1Id,
            TenantId = TenantA,
            PaymentNumber = "PAY-A",
            CurrencyCode = "USD",
            Amount = 50m,
            AllocatedAmount = 0m,
            BranchId = BranchA,
            ScopeLevel = OperationalScopeLevel.Branch,
            IdempotencyKey = "p-a",
        };
        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = TenantA,
            InvoiceNumber = "INV-AUTO",
            CurrencyCode = "USD",
            TotalAmount = 130m,
            PaidAmount = 0m,
            Status = InvoiceStatus.Issued,
            ScopeLevel = OperationalScopeLevel.Consolidated,
        };

        var payments = Substitute.For<IRecordedPaymentRepository>();
        var invoices = Substitute.For<ICustomerInvoiceRepository>();
        var allocations = Substitute.For<IPaymentAllocationRepository>();
        var refunds = Substitute.For<IPaymentRefundRepository>();
        var invoiceLines = Substitute.For<ICustomerInvoiceLineRepository>();
        var allocLines = Substitute.For<IPaymentAllocationLineRepository>();
        var refundLines = Substitute.For<IPaymentRefundLineRepository>();
        var uow = Substitute.For<IFinanceUnitOfWork>();

        payments.GetByIdAsync(payment1Id, Arg.Any<CancellationToken>()).Returns(paymentA);
        invoices.GetByIdAsync(invoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        invoiceLines
            .GetByInvoiceIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns([line1, line2]);

        var allocHandler = new AllocatePaymentCommandHandler(
            payments,
            invoices,
            allocations,
            uow,
            user,
            _ids,
            guard,
            _l,
            NullLogger<AllocatePaymentCommandHandler>.Instance,
            invoiceLines,
            allocLines
        );

        // Tenant-wide user auto-allocating 50 on BranchA payment must not spill 20 onto BranchB line2.
        var autoSpillDenied = await allocHandler.Handle(
            new AllocatePaymentCommand(
                _ids.Encrypt(payment1Id),
                _ids.Encrypt(invoiceId),
                50m,
                "auto-a"
            ),
            CancellationToken.None
        );
        autoSpillDenied.IsFailure.Should().BeTrue();
        autoSpillDenied.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        // Auto-refund on Payment 2 (which settled Line 2 only) must refund Line 2, never Line 1.
        line1.AllocatedAmount = 30m;
        line2.AllocatedAmount = 60m;
        invoice.PaidAmount = 90m;
        var paymentB = new RecordedPayment
        {
            Id = payment2Id,
            TenantId = TenantA,
            PaymentNumber = "PAY-B",
            CurrencyCode = "USD",
            Amount = 60m,
            AllocatedAmount = 60m,
            BranchId = BranchB,
            ScopeLevel = OperationalScopeLevel.Branch,
            IdempotencyKey = "p-b",
        };
        var alloc2Id = Guid.NewGuid();
        payments.GetByIdAsync(payment2Id, Arg.Any<CancellationToken>()).Returns(paymentB);
        allocations
            .GetTotalByPaymentAndInvoiceAsync(payment2Id, invoiceId, Arg.Any<CancellationToken>())
            .Returns(60m);
        allocations
            .GetByPaymentIdAsync(payment2Id, Arg.Any<CancellationToken>())
            .Returns([
                new PaymentAllocation
                {
                    Id = alloc2Id,
                    TenantId = TenantA,
                    PaymentId = payment2Id,
                    InvoiceId = invoiceId,
                    Amount = 60m,
                    IdempotencyKey = "alloc2",
                },
            ]);
        allocLines
            .GetByAllocationIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new PaymentAllocationLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantA,
                    PaymentAllocationId = alloc2Id,
                    CustomerInvoiceLineId = line2.Id,
                    Amount = 60m,
                    BranchId = BranchB,
                },
            ]);
        refunds.GetByRecordedPaymentIdAsync(payment2Id, Arg.Any<CancellationToken>()).Returns([]);

        var refundHandler = new RefundPaymentCommandHandler(
            payments,
            invoices,
            allocations,
            refunds,
            uow,
            user,
            _ids,
            guard,
            _l,
            NullLogger<RefundPaymentCommandHandler>.Instance,
            invoiceLines,
            allocLines,
            refundLines
        );
        var autoRefund = await refundHandler.Handle(
            new RefundPaymentCommand(
                _ids.Encrypt(payment2Id),
                _ids.Encrypt(invoiceId),
                50m,
                "auto-ref-2",
                "refund branch B payment",
                null
            ),
            CancellationToken.None
        );
        autoRefund.IsSuccess.Should().BeTrue();
        line1.RefundedAmount.Should().Be(0m);
        line2.RefundedAmount.Should().Be(50m);
    }

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l["finance.otherBranchesRestricted"].Returns("Other branches (restricted)");
        l[Arg.Is<string>(k => k != "finance.otherBranchesRestricted")].Returns("localized");
        l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        return l;
    }

    private static IIdEncryptionService CreateRoundTripIds()
    {
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc:{call.Arg<Guid>()}");
        ids.TryDecrypt(Arg.Any<string>())
            .Returns(call =>
            {
                var raw = call.Arg<string?>();
                if (
                    raw is not null
                    && raw.StartsWith("enc:", StringComparison.Ordinal)
                    && Guid.TryParse(raw.AsSpan(4), out var parsed)
                )
                {
                    return parsed;
                }
                return null;
            });
        return ids;
    }
}
