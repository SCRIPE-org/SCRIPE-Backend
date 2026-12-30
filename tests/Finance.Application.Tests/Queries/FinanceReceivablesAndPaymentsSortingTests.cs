using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Authorization;
using Finance.Application.Queries;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;

namespace Finance.Application.Tests.Queries;

/// <summary>
/// Verifies server-side sorting behavior and parameter forwarding for
/// <see cref="GetCustomerInvoicesQueryHandler"/> and <see cref="GetRecordedPaymentsQueryHandler"/>.
/// </summary>
public sealed class FinanceReceivablesAndPaymentsSortingTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly ICustomerInvoiceRepository _invoices =
        Substitute.For<ICustomerInvoiceRepository>();
    private readonly IRecordedPaymentRepository _payments =
        Substitute.For<IRecordedPaymentRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IContactReader _contacts = Substitute.For<IContactReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly FinanceOperationalScopeGuard _scopeGuard;

    public FinanceReceivablesAndPaymentsSortingTests()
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

        _localizer[Arg.Any<string>()].Returns("localized");
        _scopeGuard = new FinanceOperationalScopeGuard(_currentUser, _profiles, _scopeResolver);
    }

    [Fact]
    public async Task GetCustomerInvoices_ForwardsSortParametersToRepository_ForDbSortedColumns()
    {
        _invoices
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<FinanceScopeQueryFilter>(),
                "outstandingAmount",
                "asc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<CustomerInvoice>(), 0));

        var handler = new GetCustomerInvoicesQueryHandler(
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _localizer
        );

        var result = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20, SortBy: "outstandingAmount", SortDirection: "asc"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _invoices
            .Received(1)
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<FinanceScopeQueryFilter>(),
                "outstandingAmount",
                "asc",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetCustomerInvoices_SortsByPayerDisplayName_AscDescAndTieBreaksDeterministically()
    {
        var payerZ = Guid.NewGuid();
        var payerA = Guid.NewGuid();
        var payerB = Guid.NewGuid();

        var invZ = CreateInvoice(
            payerZ,
            "INV-001",
            new Guid("00000000-0000-0000-0000-000000000003")
        );
        var invA2 = CreateInvoice(
            payerA,
            "INV-002",
            new Guid("00000000-0000-0000-0000-000000000002")
        );
        var invA1 = CreateInvoice(
            payerA,
            "INV-003",
            new Guid("00000000-0000-0000-0000-000000000001")
        );
        var invB = CreateInvoice(
            payerB,
            "INV-004",
            new Guid("00000000-0000-0000-0000-000000000004")
        );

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
            .Returns(((IReadOnlyList<CustomerInvoice>)[invZ, invA2, invA1, invB], 4));

        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, string>
                {
                    [payerZ] = "Zamalek Club",
                    [payerA] = "Al-Ahly Club",
                    [payerB] = "Maadi Academy",
                }
            );

        var handler = new GetCustomerInvoicesQueryHandler(
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _localizer
        );

        var asc = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20, SortBy: "payerDisplayName", SortDirection: "ASC"),
            CancellationToken.None
        );

        asc.IsSuccess.Should().BeTrue();
        asc.Value.Items.Select(x => x.InvoiceNumber)
            .Should()
            .ContainInOrder("INV-003", "INV-002", "INV-004", "INV-001");

        var desc = await handler.Handle(
            new GetCustomerInvoicesQuery(1, 20, SortBy: "payerDisplayName", SortDirection: "desc"),
            CancellationToken.None
        );

        desc.IsSuccess.Should().BeTrue();
        desc.Value.Items.Select(x => x.InvoiceNumber)
            .Should()
            .ContainInOrder("INV-001", "INV-004", "INV-003", "INV-002");
    }

    [Fact]
    public async Task GetRecordedPayments_ForwardsSortParametersAndSortsByPayerDisplayName()
    {
        _payments
            .GetScopedPagedAsync(
                1,
                20,
                null,
                null,
                Arg.Any<FinanceScopeQueryFilter>(),
                "amount",
                "desc",
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<RecordedPayment>(), 0));

        var handler = new GetRecordedPaymentsQueryHandler(
            _payments,
            _scopeGuard,
            _currentUser,
            _ids,
            _contacts,
            _localizer
        );

        var dbSortResult = await handler.Handle(
            new GetRecordedPaymentsQuery(1, 20, SortBy: "amount", SortDirection: "desc"),
            CancellationToken.None
        );
        dbSortResult.IsSuccess.Should().BeTrue();

        var payerZ = Guid.NewGuid();
        var payerA = Guid.NewGuid();
        var payZ = CreatePayment(payerZ, "PAY-001");
        var payA = CreatePayment(payerA, "PAY-002");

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
            .Returns(((IReadOnlyList<RecordedPayment>)[payZ, payA], 2));

        _contacts
            .GetDisplayNamesByIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, string> { [payerZ] = "Zed Sports", [payerA] = "Alpha Club" }
            );

        var payerAsc = await handler.Handle(
            new GetRecordedPaymentsQuery(1, 20, SortBy: "payerDisplayName", SortDirection: "asc"),
            CancellationToken.None
        );

        payerAsc.IsSuccess.Should().BeTrue();
        payerAsc
            .Value.Items.Select(x => x.PaymentNumber)
            .Should()
            .ContainInOrder("PAY-002", "PAY-001");
    }

    private CustomerInvoice CreateInvoice(Guid payerContactId, string invoiceNumber, Guid id) =>
        new()
        {
            Id = id,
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
