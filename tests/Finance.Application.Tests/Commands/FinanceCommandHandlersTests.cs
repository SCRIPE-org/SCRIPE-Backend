using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Tests.Commands;

public sealed class FinanceCommandHandlersTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _payerId = Guid.NewGuid();
    private readonly ICustomerInvoiceRepository _invoices =
        Substitute.For<ICustomerInvoiceRepository>();
    private readonly ICustomerInvoiceLineRepository _lines =
        Substitute.For<ICustomerInvoiceLineRepository>();
    private readonly IRecordedPaymentRepository _payments =
        Substitute.For<IRecordedPaymentRepository>();
    private readonly IPaymentAllocationRepository _allocations =
        Substitute.For<IPaymentAllocationRepository>();
    private readonly IPaymentReceiptRepository _receipts =
        Substitute.For<IPaymentReceiptRepository>();
    private readonly IPaymentRefundRepository _refunds = Substitute.For<IPaymentRefundRepository>();
    private readonly IFinanceUnitOfWork _unitOfWork = Substitute.For<IFinanceUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IContactReader _contacts = Substitute.For<IContactReader>();
    private readonly IPriceSnapshotFinanceReader _priceSnapshots =
        Substitute.For<IPriceSnapshotFinanceReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    public FinanceCommandHandlersTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"encrypted-{call.Arg<Guid>()}");
        _ids.TryDecrypt("customer").Returns(_customerId);
        _ids.TryDecrypt("payer").Returns(_payerId);
        _ids.TryDecrypt("payment").Returns(Guid.NewGuid());
        _ids.TryDecrypt("invoice").Returns(Guid.NewGuid());
        _contacts
            .GetByIdAsync(_tenantId, _customerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(_customerId, _tenantId, "Customer")));
        _contacts
            .GetByIdAsync(_tenantId, _payerId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(_payerId, _tenantId, "Payer")));
        _invoices
            .InvoiceNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _payments
            .PaymentNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _receipts
            .ReceiptNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _l[Arg.Any<string>()].Returns("localized");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
    }

    [Fact]
    public async Task IssueInvoice_CalculatesTotalsAndWritesOnlyFinanceOwnedRows()
    {
        CustomerInvoice? capturedInvoice = null;
        var capturedLines = new List<CustomerInvoiceLine>();
        await _invoices.AddAsync(
            Arg.Do<CustomerInvoice>(invoice => capturedInvoice = invoice),
            Arg.Any<CancellationToken>()
        );
        await _lines.AddAsync(
            Arg.Do<CustomerInvoiceLine>(line => capturedLines.Add(line)),
            Arg.Any<CancellationToken>()
        );

        var result = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    null,
                    null,
                    null,
                    "usd",
                    null,
                    "operator",
                    "reference",
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            2m,
                            50m,
                            10m,
                            4.5m
                        ),
                    ]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        capturedInvoice.Should().NotBeNull();
        capturedInvoice!.TenantId.Should().Be(_tenantId);
        capturedInvoice.CurrencyCode.Should().Be("USD");
        capturedInvoice.SubtotalAmount.Should().Be(100m);
        capturedInvoice.DiscountAmount.Should().Be(10m);
        capturedInvoice.TaxAmount.Should().Be(4.5m);
        capturedInvoice.TotalAmount.Should().Be(94.5m);
        capturedLines.Should().ContainSingle();
        capturedLines[0].InvoiceId.Should().Be(capturedInvoice.Id);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public Task IssueInvoice_RejectsLineInputExceedingFinanceStorageScale() =>
        AssertInvoiceAmountRejected(quantity: 1m, unitAmount: 12.34567m);

    [Fact]
    public Task IssueInvoice_RejectsUnrepresentableDerivedLineTotal() =>
        AssertInvoiceAmountRejected(quantity: 0.0001m, unitAmount: 0.0001m);

    private async Task AssertInvoiceAmountRejected(decimal quantity, decimal unitAmount)
    {
        var result = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    null,
                    null,
                    null,
                    "USD",
                    null,
                    null,
                    null,
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            quantity,
                            unitAmount,
                            0m,
                            0m
                        ),
                    ]
                ),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueInvoice_ConcurrentReservationInvoiceReturnsOperationConflict()
    {
        _ids.TryDecrypt("reservation").Returns(Guid.NewGuid());
        var uniqueViolation = new DbUpdateException("The reservation already has an invoice.");
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.CustomerInvoiceNumber
            )
            .Returns(false);
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.CustomerInvoiceReservation
            )
            .Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var result = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    "reservation",
                    null,
                    null,
                    null,
                    "USD",
                    null,
                    null,
                    null,
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            1m,
                            20m,
                            0m,
                            0m
                        ),
                    ]
                ),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        _unitOfWork
            .Received(1)
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.CustomerInvoiceNumber
            );
        _unitOfWork
            .Received(1)
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.CustomerInvoiceReservation
            );
    }

    [Fact]
    public async Task IssueInvoice_FailsClosedWhenPayerDoesNotBelongToEffectiveTenant()
    {
        _contacts
            .GetByIdAsync(_tenantId, _payerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<ContactSummary>(Error.NotFound(ErrorCodes.NotFound, "missing")));

        var result = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    null,
                    null,
                    null,
                    "USD",
                    null,
                    null,
                    null,
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            1m,
                            20m,
                            0m,
                            0m
                        ),
                    ]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueInvoice_RejectsSnapshotThatDoesNotMatchTheFinanceReceivable()
    {
        var snapshotId = Guid.NewGuid();
        _ids.TryDecrypt("snapshot").Returns(snapshotId);
        _priceSnapshots
            .GetConfirmedAsync(_tenantId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(
                new ConfirmedPriceSnapshotSummary(
                    snapshotId,
                    _tenantId,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    _payerId,
                    "USD",
                    999m,
                    IsBound: true
                )
            );

        var result = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    "snapshot",
                    null,
                    null,
                    "USD",
                    null,
                    null,
                    null,
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            1m,
                            20m,
                            0m,
                            0m
                        ),
                    ]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueInvoice_IdempotencyKeyReplay_ReturnsExistingInvoiceIdAndRejectsPayloadMismatch()
    {
        var existingInvoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            InvoiceNumber = "INV-100",
            Status = InvoiceStatus.Issued,
            CustomerContactId = _customerId,
            PayerContactId = _payerId,
            CurrencyCode = "USD",
            SubtotalAmount = 90m,
            DiscountAmount = 0m,
            TaxAmount = 0m,
            TotalAmount = 90m,
            SourceReference = "idem-inv-key-001",
        };
        _invoices
            .FindAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<CustomerInvoice, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([existingInvoice]);

        // Replay with identical facts even when SourceReference is also provided
        var replayResult = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    null,
                    null,
                    null,
                    "USD",
                    null,
                    "operator",
                    "BATCH-2026",
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            1m,
                            90m,
                            0m,
                            0m
                        ),
                    ],
                    IdempotencyKey: "idem-inv-key-001"
                ),
                CancellationToken.None
            );

        replayResult.IsSuccess.Should().BeTrue();
        replayResult.Value.Should().Be($"encrypted-{existingInvoice.Id}");
        await _invoices
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerInvoice>(), Arg.Any<CancellationToken>());

        // Replay with mismatched total amount returns OperationConflict
        var mismatchResult = await CreateInvoiceHandler()
            .Handle(
                new IssueCustomerInvoiceCommand(
                    "customer",
                    "payer",
                    null,
                    null,
                    null,
                    null,
                    "USD",
                    null,
                    "operator",
                    "BATCH-2026",
                    [
                        new FinanceInvoiceLineInput(
                            "Court rental",
                            InvoiceLineType.Charge,
                            1m,
                            120m,
                            0m,
                            0m
                        ),
                    ],
                    IdempotencyKey: "idem-inv-key-001"
                ),
                CancellationToken.None
            );

        mismatchResult.IsFailure.Should().BeTrue();
        mismatchResult.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task RecordPayment_ReplayReturnsExistingFactWithoutSecondWrite()
    {
        var existing = new RecordedPayment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 50m,
            Method = PaymentMethod.Cash,
            PayerContactId = _payerId,
            IdempotencyKey = "payment-key",
            ExternalReference = "receipt",
            Reason = "cash desk",
            RecordedAtUtc = DateTime.UtcNow,
        };
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns(existing);

        var result = await CreatePaymentHandler()
            .Handle(ValidPaymentCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WasIdempotentReplay.Should().BeTrue();
        result.Value.Id.Should().Be($"encrypted-{existing.Id}");
        await _payments
            .DidNotReceive()
            .AddAsync(Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_ReusedKeyWithDifferentFactsIsRejected()
    {
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 49m,
                    Method = PaymentMethod.Cash,
                    PayerContactId = _payerId,
                    IdempotencyKey = "payment-key",
                    ExternalReference = "receipt",
                    Reason = "cash desk",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );

        var result = await CreatePaymentHandler()
            .Handle(ValidPaymentCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _payments
            .DidNotReceive()
            .AddAsync(Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_RejectsAmountThatWouldBeRoundedByFinanceStorage()
    {
        var result = await CreatePaymentHandler()
            .Handle(ValidPaymentCommand() with { Amount = 12.34567m }, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _payments
            .DidNotReceive()
            .GetByIdempotencyKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_ConcurrentUniqueWinnerDiscardsFailedTrackedPaymentBeforeReplay()
    {
        var winner = new RecordedPayment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 50m,
            Method = PaymentMethod.Cash,
            PayerContactId = _payerId,
            IdempotencyKey = "payment-key",
            ExternalReference = "receipt",
            Reason = "cash desk",
            RecordedAtUtc = DateTime.UtcNow,
        };
        var uniqueViolation = new DbUpdateException(
            "Unique payment key was committed by a concurrent request."
        );
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns((RecordedPayment?)null, winner);
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var result = await CreatePaymentHandler()
            .Handle(ValidPaymentCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WasIdempotentReplay.Should().BeTrue();
        result.Value.Id.Should().Be($"encrypted-{winner.Id}");
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
        await _payments
            .Received(2)
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_UnknownPersistenceFailurePropagatesAfterDiscardingFailedTrackedPayment()
    {
        var persistenceFailure = new DbUpdateException("Unclassified persistence failure.");
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns((RecordedPayment?)null);
        _unitOfWork
            .IsUniqueConstraintViolation(
                persistenceFailure,
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Returns(false);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(persistenceFailure));

        var act = () =>
            CreatePaymentHandler().Handle(ValidPaymentCommand(), CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateException>();
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Fact]
    public async Task RecordPayment_UniqueViolationWithoutIdempotencyWinnerPropagatesOriginalFailure()
    {
        var uniqueViolation = new DbUpdateException("An unrelated unique constraint was violated.");
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns((RecordedPayment?)null);
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var act = () =>
            CreatePaymentHandler().Handle(ValidPaymentCommand(), CancellationToken.None);

        var thrown = await act.Should()
            .ThrowAsync<DbUpdateException>()
            .WithMessage(uniqueViolation.Message);
        thrown.Which.Should().BeSameAs(uniqueViolation);
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
        await _payments
            .Received(2)
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_UniqueViolationWithDifferentPayloadWinnerReturnsConflict()
    {
        var winner = new RecordedPayment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 49m,
            Method = PaymentMethod.Cash,
            PayerContactId = _payerId,
            IdempotencyKey = "payment-key",
            ExternalReference = "receipt",
            Reason = "cash desk",
            RecordedAtUtc = DateTime.UtcNow,
        };
        var uniqueViolation = new DbUpdateException("A competing payment won the idempotency key.");
        _payments
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>())
            .Returns((RecordedPayment?)null, winner);
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
            )
            .Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var result = await CreatePaymentHandler()
            .Handle(ValidPaymentCommand(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
        await _payments
            .Received(2)
            .GetByIdempotencyKeyAsync("payment-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordPayment_CancelledSaveDiscardsFailedTrackedPaymentAndRemainsCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var ct = cancellation.Token;
        _payments.GetByIdempotencyKeyAsync("payment-key", ct).Returns((RecordedPayment?)null);
        _unitOfWork.SaveChangesAsync(ct).Returns(Task.FromCanceled<int>(ct));

        var act = () => CreatePaymentHandler().Handle(ValidPaymentCommand(), ct);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Fact]
    public async Task RecordPayment_FailsClosedWhenResourceLinkedRecordHasNoScopedProfile()
    {
        _ids.TryDecrypt("resource").Returns(Guid.NewGuid());

        var result = await CreatePaymentHandler()
            .Handle(
                ValidPaymentCommand() with
                {
                    SchedulableResourceId = "resource",
                },
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _payments
            .DidNotReceive()
            .AddAsync(Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AllocatePayment_RejectsAmountThatWouldBeRoundedByFinanceStorage()
    {
        var result = await CreateAllocationHandler()
            .Handle(
                new AllocatePaymentCommand("payment", "invoice", 12.34567m, "allocation-key"),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _payments.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AllocatePayment_RecordsPartialAllocationAndAdvancesBothConcurrencyTokens()
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        var payment = new RecordedPayment
        {
            Id = paymentId,
            TenantId = _tenantId,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 100m,
            AllocatedAmount = 0m,
            PayerContactId = _payerId,
            IdempotencyKey = "origin",
            RecordedAtUtc = DateTime.UtcNow,
        };
        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = _tenantId,
            InvoiceNumber = "INV-1",
            CurrencyCode = "USD",
            TotalAmount = 100m,
            PaidAmount = 0m,
            CustomerContactId = _customerId,
            PayerContactId = _payerId,
            IssuedAtUtc = DateTime.UtcNow,
        };
        _payments.GetByIdAsync(paymentId, Arg.Any<CancellationToken>()).Returns(payment);
        _invoices.GetByIdAsync(invoiceId, Arg.Any<CancellationToken>()).Returns(invoice);

        PaymentAllocation? captured = null;
        await _allocations.AddAsync(
            Arg.Do<PaymentAllocation>(allocation => captured = allocation),
            Arg.Any<CancellationToken>()
        );

        var result = await CreateAllocationHandler()
            .Handle(
                new AllocatePaymentCommand("payment", "invoice", 40m, "allocation-key"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        payment.AllocatedAmount.Should().Be(40m);
        payment.Status.Should().Be(PaymentStatus.PartiallyAllocated);
        payment.Version.Should().Be(2);
        invoice.PaidAmount.Should().Be(40m);
        invoice.Status.Should().Be(InvoiceStatus.PartiallyPaid);
        invoice.Version.Should().Be(2);
        captured.Should().NotBeNull();
        captured!.Amount.Should().Be(40m);
        captured.IdempotencyKey.Should().Be("allocation-key");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(40, true)]
    [InlineData(41, false)]
    public async Task AllocatePayment_ResolvesConcurrentSameKeyWinnerAfterConcurrencyConflict(
        int attemptedAmount,
        bool expectedReplay
    )
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 100m,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        _invoices
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = invoiceId,
                    TenantId = _tenantId,
                    InvoiceNumber = "INV-1",
                    CurrencyCode = "USD",
                    TotalAmount = 100m,
                    CustomerContactId = _customerId,
                    PayerContactId = _payerId,
                    IssuedAtUtc = DateTime.UtcNow,
                }
            );

        var winner = new PaymentAllocation
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PaymentId = paymentId,
            InvoiceId = invoiceId,
            Amount = 40m,
            AllocatedAtUtc = DateTime.UtcNow,
            IdempotencyKey = "allocation-key",
        };
        _allocations
            .GetByIdempotencyKeyAsync("allocation-key", Arg.Any<CancellationToken>())
            .Returns((PaymentAllocation?)null, winner);
        var concurrencyConflict = new DbUpdateConcurrencyException("Concurrent winner committed.");
        _unitOfWork.IsConcurrencyConflict(concurrencyConflict).Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(concurrencyConflict));

        var result = await CreateAllocationHandler()
            .Handle(
                new AllocatePaymentCommand("payment", "invoice", attemptedAmount, "allocation-key"),
                CancellationToken.None
            );

        if (expectedReplay)
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.WasIdempotentReplay.Should().BeTrue();
            result.Value.Id.Should().Be(_ids.Encrypt(winner.Id));
        }
        else
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }

        await _allocations
            .Received(2)
            .GetByIdempotencyKeyAsync("allocation-key", Arg.Any<CancellationToken>());
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Fact]
    public async Task AllocatePayment_RejectsOverAllocationWithoutCreatingFinancialFact()
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 10m,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        _invoices
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = invoiceId,
                    TenantId = _tenantId,
                    InvoiceNumber = "INV-1",
                    CurrencyCode = "USD",
                    TotalAmount = 100m,
                    CustomerContactId = _customerId,
                    PayerContactId = _payerId,
                    IssuedAtUtc = DateTime.UtcNow,
                }
            );

        var result = await CreateAllocationHandler()
            .Handle(
                new AllocatePaymentCommand("payment", "invoice", 20m, "allocation-key"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _allocations
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentAllocation>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueReceipt_IsIdempotentAndCannotIssueForADifferentPayment()
    {
        var paymentId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 50m,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );

        PaymentReceipt? captured = null;
        await _receipts.AddAsync(
            Arg.Do<PaymentReceipt>(receipt => captured = receipt),
            Arg.Any<CancellationToken>()
        );

        var result = await CreateReceiptHandler()
            .Handle(
                new IssuePaymentReceiptCommand("payment", "receipt-key", "cash acknowledgement"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.RecordedPaymentId.Should().Be(paymentId);
        captured.IdempotencyKey.Should().Be("receipt-key");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        _receipts
            .GetByIdempotencyKeyAsync("receipt-key", Arg.Any<CancellationToken>())
            .Returns(captured);
        var replay = await CreateReceiptHandler()
            .Handle(
                new IssuePaymentReceiptCommand("payment", "receipt-key", "cash acknowledgement"),
                CancellationToken.None
            );
        replay.IsSuccess.Should().BeTrue();
        replay.Value.WasIdempotentReplay.Should().BeTrue();

        var changedPayload = await CreateReceiptHandler()
            .Handle(
                new IssuePaymentReceiptCommand("payment", "receipt-key", "different notes"),
                CancellationToken.None
            );
        changedPayload.IsSuccess.Should().BeFalse();
        changedPayload.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task IssueReceipt_UniqueViolationWithoutIdempotencyWinnerPropagatesOriginalFailure()
    {
        var paymentId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 50m,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        _receipts
            .GetByIdempotencyKeyAsync("receipt-key", Arg.Any<CancellationToken>())
            .Returns((PaymentReceipt?)null);
        var uniqueViolation = new DbUpdateException(
            "An unrelated receipt-number constraint was violated."
        );
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.PaymentReceiptIdempotencyKey
            )
            .Returns(false);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var act = () =>
            CreateReceiptHandler()
                .Handle(
                    new IssuePaymentReceiptCommand(
                        "payment",
                        "receipt-key",
                        "cash acknowledgement"
                    ),
                    CancellationToken.None
                );

        var thrown = await act.Should()
            .ThrowAsync<DbUpdateException>()
            .WithMessage(uniqueViolation.Message);
        thrown.Which.Should().BeSameAs(uniqueViolation);
        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Theory]
    [InlineData("cash acknowledgement", true)]
    [InlineData("changed notes", false)]
    public async Task IssueReceipt_UniqueViolationWithWinnerReplaysOnlyMatchingPayload(
        string winningNotes,
        bool expectedReplay
    )
    {
        var paymentId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 50m,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        var winner = new PaymentReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            RecordedPaymentId = paymentId,
            ReceiptNumber = "REC-1",
            IdempotencyKey = "receipt-key",
            IssuedAtUtc = DateTime.UtcNow,
            AcknowledgementNotes = winningNotes,
        };
        var uniqueViolation = new DbUpdateException("A competing receipt won the idempotency key.");
        _receipts
            .GetByIdempotencyKeyAsync("receipt-key", Arg.Any<CancellationToken>())
            .Returns((PaymentReceipt?)null, winner);
        _unitOfWork
            .IsUniqueConstraintViolation(
                uniqueViolation,
                FinanceUniqueConstraint.PaymentReceiptIdempotencyKey
            )
            .Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(uniqueViolation));

        var result = await CreateReceiptHandler()
            .Handle(
                new IssuePaymentReceiptCommand("payment", "receipt-key", "cash acknowledgement"),
                CancellationToken.None
            );

        if (expectedReplay)
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.WasIdempotentReplay.Should().BeTrue();
            result.Value.Id.Should().Be(_ids.Encrypt(winner.Id));
        }
        else
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }

        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
        await _receipts
            .Received(2)
            .GetByIdempotencyKeyAsync("receipt-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refund_RejectsAmountThatWouldBeRoundedByFinanceStorage()
    {
        var result = await CreateRefundHandler()
            .Handle(
                new RefundPaymentCommand(
                    "payment",
                    "invoice",
                    12.34567m,
                    "refund-key",
                    "reason",
                    null
                ),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _payments.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refund_RecordsCorrectionAndReopensExactAllocatedPaymentInvoicePair()
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        var payment = new RecordedPayment
        {
            Id = paymentId,
            TenantId = _tenantId,
            PaymentNumber = "PAY-1",
            CurrencyCode = "USD",
            Amount = 100m,
            AllocatedAmount = 100m,
            Status = PaymentStatus.Allocated,
            PayerContactId = _payerId,
            IdempotencyKey = "origin",
            RecordedAtUtc = DateTime.UtcNow,
        };
        var invoice = new CustomerInvoice
        {
            Id = invoiceId,
            TenantId = _tenantId,
            InvoiceNumber = "INV-1",
            CurrencyCode = "USD",
            TotalAmount = 100m,
            PaidAmount = 100m,
            Status = InvoiceStatus.Paid,
            CustomerContactId = _customerId,
            PayerContactId = _payerId,
            IssuedAtUtc = DateTime.UtcNow,
        };
        _payments.GetByIdAsync(paymentId, Arg.Any<CancellationToken>()).Returns(payment);
        _invoices.GetByIdAsync(invoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        _allocations
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(100m);
        _refunds
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(0m);

        PaymentRefund? captured = null;
        await _refunds.AddAsync(
            Arg.Do<PaymentRefund>(refund => captured = refund),
            Arg.Any<CancellationToken>()
        );

        var result = await CreateRefundHandler()
            .Handle(
                new RefundPaymentCommand(
                    "payment",
                    "invoice",
                    40m,
                    "refund-key",
                    "Service not delivered",
                    "bank-ref"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Amount.Should().Be(40m);
        payment.AllocatedAmount.Should().Be(60m);
        payment.Status.Should().Be(PaymentStatus.PartiallyAllocated);
        invoice.PaidAmount.Should().Be(60m);
        invoice.Status.Should().Be(InvoiceStatus.PartiallyPaid);
        payment.Version.Should().Be(2);
        invoice.Version.Should().Be(2);
    }

    [Theory]
    [InlineData(40, true, true)]
    [InlineData(41, true, false)]
    [InlineData(40, false, false)]
    public async Task Refund_ResolvesConcurrentSameKeyWinnerAfterConcurrencyFailure(
        int attemptedAmount,
        bool winnerExists,
        bool expectedReplay
    )
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 100m,
                    AllocatedAmount = 100m,
                    Status = PaymentStatus.Allocated,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        _invoices
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = invoiceId,
                    TenantId = _tenantId,
                    InvoiceNumber = "INV-1",
                    CurrencyCode = "USD",
                    TotalAmount = 100m,
                    PaidAmount = 100m,
                    Status = InvoiceStatus.Paid,
                    CustomerContactId = _customerId,
                    PayerContactId = _payerId,
                    IssuedAtUtc = DateTime.UtcNow,
                }
            );
        _allocations
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(100m);
        _refunds
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(0m);
        var winner = new PaymentRefund
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            RecordedPaymentId = paymentId,
            CustomerInvoiceId = invoiceId,
            CurrencyCode = "USD",
            Amount = 40m,
            IdempotencyKey = "refund-key",
            Reason = "Service not delivered",
            ExternalReference = "bank-ref",
            RefundedAtUtc = DateTime.UtcNow,
        };
        if (winnerExists)
        {
            _refunds
                .GetByIdempotencyKeyAsync("refund-key", Arg.Any<CancellationToken>())
                .Returns((PaymentRefund?)null, winner);
        }
        else
        {
            _refunds
                .GetByIdempotencyKeyAsync("refund-key", Arg.Any<CancellationToken>())
                .Returns((PaymentRefund?)null);
        }
        var concurrencyConflict = new DbUpdateConcurrencyException("Concurrent refund won.");
        _unitOfWork.IsConcurrencyConflict(concurrencyConflict).Returns(true);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(concurrencyConflict));

        var result = await CreateRefundHandler()
            .Handle(
                new RefundPaymentCommand(
                    "payment",
                    "invoice",
                    attemptedAmount,
                    "refund-key",
                    "Service not delivered",
                    "bank-ref"
                ),
                CancellationToken.None
            );

        if (expectedReplay)
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.WasIdempotentReplay.Should().BeTrue();
            result.Value.Id.Should().Be(_ids.Encrypt(winner.Id));
        }
        else if (winnerExists)
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        }
        else
        {
            result.IsFailure.Should().BeTrue();
            result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        }

        _unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
        await _refunds
            .Received(2)
            .GetByIdempotencyKeyAsync("refund-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refund_RejectsAmountNotAllocatedToExactPaymentInvoicePair()
    {
        var paymentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        _ids.TryDecrypt("payment").Returns(paymentId);
        _ids.TryDecrypt("invoice").Returns(invoiceId);
        _payments
            .GetByIdAsync(paymentId, Arg.Any<CancellationToken>())
            .Returns(
                new RecordedPayment
                {
                    Id = paymentId,
                    TenantId = _tenantId,
                    PaymentNumber = "PAY-1",
                    CurrencyCode = "USD",
                    Amount = 100m,
                    AllocatedAmount = 100m,
                    Status = PaymentStatus.Allocated,
                    PayerContactId = _payerId,
                    IdempotencyKey = "origin",
                    RecordedAtUtc = DateTime.UtcNow,
                }
            );
        _invoices
            .GetByIdAsync(invoiceId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerInvoice
                {
                    Id = invoiceId,
                    TenantId = _tenantId,
                    InvoiceNumber = "INV-1",
                    CurrencyCode = "USD",
                    TotalAmount = 100m,
                    PaidAmount = 100m,
                    Status = InvoiceStatus.Paid,
                    CustomerContactId = _customerId,
                    PayerContactId = _payerId,
                    IssuedAtUtc = DateTime.UtcNow,
                }
            );
        _allocations
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(20m);
        _refunds
            .GetTotalByPaymentAndInvoiceAsync(paymentId, invoiceId, Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await CreateRefundHandler()
            .Handle(
                new RefundPaymentCommand(
                    "payment",
                    "invoice",
                    40m,
                    "refund-key",
                    "Service not delivered",
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _refunds
            .DidNotReceive()
            .AddAsync(Arg.Any<PaymentRefund>(), Arg.Any<CancellationToken>());
    }

    private IssueCustomerInvoiceCommandHandler CreateInvoiceHandler() =>
        new(
            _invoices,
            _lines,
            _unitOfWork,
            _currentUser,
            _ids,
            _contacts,
            _priceSnapshots,
            ScopeGuard(),
            _l,
            Substitute.For<ILogger<IssueCustomerInvoiceCommandHandler>>()
        );

    private RecordExternalPaymentCommandHandler CreatePaymentHandler() =>
        new(
            _payments,
            _unitOfWork,
            _currentUser,
            _ids,
            _contacts,
            ScopeGuard(),
            _l,
            Substitute.For<ILogger<RecordExternalPaymentCommandHandler>>()
        );

    private AllocatePaymentCommandHandler CreateAllocationHandler() =>
        new(
            _payments,
            _invoices,
            _allocations,
            _unitOfWork,
            _currentUser,
            _ids,
            ScopeGuard(),
            _l,
            Substitute.For<ILogger<AllocatePaymentCommandHandler>>()
        );

    private IssuePaymentReceiptCommandHandler CreateReceiptHandler() =>
        new(
            _payments,
            _receipts,
            _unitOfWork,
            _currentUser,
            _ids,
            ScopeGuard(),
            _l,
            Substitute.For<ILogger<IssuePaymentReceiptCommandHandler>>()
        );

    private RefundPaymentCommandHandler CreateRefundHandler() =>
        new(
            _payments,
            _invoices,
            _allocations,
            _refunds,
            _unitOfWork,
            _currentUser,
            _ids,
            ScopeGuard(),
            _l,
            Substitute.For<ILogger<RefundPaymentCommandHandler>>()
        );

    private FinanceOperationalScopeGuard ScopeGuard() =>
        new(_currentUser, _profiles, _scopeResolver);

    private static RecordExternalPaymentCommand ValidPaymentCommand() =>
        new(
            "payer",
            null,
            null,
            null,
            PaymentMethod.Cash,
            "USD",
            50m,
            "payment-key",
            "receipt",
            "cash desk"
        );
}
