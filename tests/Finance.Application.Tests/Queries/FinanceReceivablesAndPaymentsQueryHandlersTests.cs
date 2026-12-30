using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Queries;

public sealed class FinanceReceivablesAndPaymentsQueryHandlersTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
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
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IContactReader _contacts = Substitute.For<IContactReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly FinanceOperationalScopeGuard _scopeGuard;

    public FinanceReceivablesAndPaymentsQueryHandlersTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("finance.receivables.view").Returns(true);
        _currentUser.HasPermission("finance.payments.view").Returns(true);

        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>()}");
        _ids.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        _invoices
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        _payments
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        _scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        _l[Arg.Any<string>()].Returns("localized");
        _scopeGuard = new FinanceOperationalScopeGuard(_currentUser, _profiles, _scopeResolver);
    }

    [Fact]
    public async Task GetCustomerInvoices_PopulatesPayerDisplayNameInSingleBatchWithoutNPlusOneAndPreservesEncryptedIds()
    {
        var payerA = Guid.NewGuid();
        var payerB = Guid.NewGuid();
        var foreignOrMissingPayer = Guid.NewGuid();

        var inv1 = CreateInvoice(payerA, "INV-1001");
        var inv2 = CreateInvoice(payerA, "INV-1002");
        var inv3 = CreateInvoice(payerB, "INV-1003");
        var inv4 = CreateInvoice(foreignOrMissingPayer, "INV-1004");

        _invoices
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
            .Returns(((IReadOnlyList<CustomerInvoice>)[inv1, inv2, inv3, inv4], 4));

        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, string>
                {
                    [payerA] = "Al-Ahly Sporting Club",
                    [payerB] = "Maadi Sports Academy",
                }
            );

        var handler = new GetCustomerInvoicesQueryHandler(
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(4);
        result.Value.Items.Should().HaveCount(4);

        result.Value.Items[0].PayerContactId.Should().Be($"enc-{payerA}");
        result.Value.Items[0].PayerDisplayName.Should().Be("Al-Ahly Sporting Club");

        result.Value.Items[1].PayerContactId.Should().Be($"enc-{payerA}");
        result.Value.Items[1].PayerDisplayName.Should().Be("Al-Ahly Sporting Club");

        result.Value.Items[2].PayerContactId.Should().Be($"enc-{payerB}");
        result.Value.Items[2].PayerDisplayName.Should().Be("Maadi Sports Academy");

        // Foreign or missing contact must resolve to null (never plaintext Guid or ciphertext display).
        result.Value.Items[3].PayerContactId.Should().Be($"enc-{foreignOrMissingPayer}");
        result.Value.Items[3].PayerDisplayName.Should().BeNull();

        await _contacts
            .Received(1)
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null
                    && ids.Count == 3
                    && ids.Contains(payerA)
                    && ids.Contains(payerB)
                    && ids.Contains(foreignOrMissingPayer)
                ),
                Arg.Any<CancellationToken>()
            );
        await _contacts
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCustomerInvoices_WhenPageEmpty_DoesNotCallContactReader()
    {
        _invoices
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
            .Returns((Array.Empty<CustomerInvoice>(), 0));

        var handler = new GetCustomerInvoicesQueryHandler(
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        await _contacts
            .DidNotReceive()
            .GetDisplayNamesByIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetCustomerInvoiceById_PopulatesPayerDisplayNameAndPreservesEncryptedIds()
    {
        var payerId = Guid.NewGuid();
        var invoice = CreateInvoice(payerId, "INV-DETAIL-1");
        _ids.TryDecrypt("enc-inv").Returns(invoice.Id);
        _invoices.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        _lines
            .GetByInvoiceIdAsync(invoice.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CustomerInvoiceLine>());
        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null && ids.Count == 1 && ids.Contains(payerId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [payerId] = "Gezira Sporting Club" });

        var handler = new GetCustomerInvoiceByIdQueryHandler(
            _invoices,
            _lines,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoiceByIdQuery("enc-inv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.CustomerContactId.Should().Be($"enc-{invoice.CustomerContactId}");
        result.Value.PayerContactId.Should().Be($"enc-{payerId}");
        result.Value.PayerDisplayName.Should().Be("Gezira Sporting Club");
        await _contacts
            .Received(1)
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetCustomerInvoiceById_WhenOperationalScopeDenied_DoesNotLookupContactName()
    {
        var profileId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var invoice = CreateInvoice(Guid.NewGuid(), "INV-DENIED");
        invoice.FacilityResourceProfileId = profileId;

        _ids.TryDecrypt("enc-inv-denied").Returns(invoice.Id);
        _invoices.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        _profiles
            .GetByIdAsync(_tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new FacilityResourceProfileSummary(
                        profileId,
                        _tenantId,
                        "Court 1",
                        true,
                        true,
                        1,
                        facilityId,
                        siteId
                    )
                )
            );
        _scopeResolver
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new GetCustomerInvoiceByIdQueryHandler(
            _invoices,
            _lines,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var result = await handler.Handle(
            new GetCustomerInvoiceByIdQuery("enc-inv-denied"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _contacts
            .DidNotReceive()
            .GetDisplayNamesByIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetRecordedPayments_PopulatesPayerDisplayNameInSingleBatch()
    {
        var payerA = Guid.NewGuid();
        var payerForeign = Guid.NewGuid();
        var pay1 = CreatePayment(payerA, "PAY-1001");
        var pay2 = CreatePayment(payerForeign, "PAY-1002");

        _payments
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
            .Returns(((IReadOnlyList<RecordedPayment>)[pay1, pay2], 2));

        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [payerA] = "Shooting Club" });

        var handler = new GetRecordedPaymentsQueryHandler(
            _payments,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var result = await handler.Handle(
            new GetRecordedPaymentsQuery(1, 20),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items[0].PayerContactId.Should().Be($"enc-{payerA}");
        result.Value.Items[0].PayerDisplayName.Should().Be("Shooting Club");
        result.Value.Items[1].PayerContactId.Should().Be($"enc-{payerForeign}");
        result.Value.Items[1].PayerDisplayName.Should().BeNull();
        await _contacts
            .Received(1)
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null
                    && ids.Count == 2
                    && ids.Contains(payerA)
                    && ids.Contains(payerForeign)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetRecordedPaymentByIdAndTimeline_PopulatePayerDisplayName()
    {
        var payerId = Guid.NewGuid();
        var payment = CreatePayment(payerId, "PAY-TIMELINE-1");
        _ids.TryDecrypt("enc-pay").Returns(payment.Id);
        _payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _allocations
            .GetByPaymentIdAsync(payment.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<PaymentAllocation>());
        _receipts
            .GetByRecordedPaymentIdAsync(payment.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<PaymentReceipt>());
        _refunds
            .GetByRecordedPaymentIdAsync(payment.Id, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<PaymentRefund>());
        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids != null && ids.Count == 1 && ids.Contains(payerId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [payerId] = "Wadi Degla SC" });

        var detailHandler = new GetRecordedPaymentByIdQueryHandler(
            _payments,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );
        var timelineHandler = new GetRecordedPaymentTimelineQueryHandler(
            _payments,
            _allocations,
            _receipts,
            _refunds,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _l
        );

        var detailResult = await detailHandler.Handle(
            new GetRecordedPaymentByIdQuery("enc-pay"),
            CancellationToken.None
        );
        var timelineResult = await timelineHandler.Handle(
            new GetRecordedPaymentTimelineQuery("enc-pay"),
            CancellationToken.None
        );

        detailResult.IsSuccess.Should().BeTrue();
        detailResult.Value.PayerDisplayName.Should().Be("Wadi Degla SC");
        detailResult.Value.PayerContactId.Should().Be($"enc-{payerId}");

        timelineResult.IsSuccess.Should().BeTrue();
        timelineResult.Value.Payment.PayerDisplayName.Should().Be("Wadi Degla SC");
        timelineResult.Value.Payment.PayerContactId.Should().Be($"enc-{payerId}");
    }

    private CustomerInvoice CreateInvoice(Guid payerContactId, string invoiceNumber) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            InvoiceNumber = invoiceNumber,
            Status = InvoiceStatus.Issued,
            CustomerContactId = Guid.NewGuid(),
            PayerContactId = payerContactId,
            CurrencyCode = "EGP",
            SubtotalAmount = 500m,
            TotalAmount = 500m,
            IssuedAtUtc = DateTime.UtcNow,
        };

    private RecordedPayment CreatePayment(Guid payerContactId, string paymentNumber) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PaymentNumber = paymentNumber,
            Status = PaymentStatus.Recorded,
            Method = PaymentMethod.Card,
            CurrencyCode = "EGP",
            Amount = 500m,
            AllocatedAmount = 0m,
            PayerContactId = payerContactId,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedByActorId = Guid.NewGuid(),
            IdempotencyKey = Guid.NewGuid().ToString("N"),
        };
}
