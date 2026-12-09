using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Finance.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Finance.Application.Tests.Queries;

public sealed class FinanceAnalyticsQueryHandlersTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly IFinanceAnalyticsRepository _analytics =
        Substitute.For<IFinanceAnalyticsRepository>();
    private readonly ICustomerInvoiceRepository _invoices =
        Substitute.For<ICustomerInvoiceRepository>();
    private readonly IRecordedPaymentRepository _payments =
        Substitute.For<IRecordedPaymentRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly FinanceOperationalScopeGuard _scopeGuard;

    public FinanceAnalyticsQueryHandlersTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("finance.receivables.view").Returns(true);
        _currentUser.HasPermission("finance.payments.view").Returns(true);

        _ids.Encrypt(Arg.Any<Guid>()).Returns(c => $"enc-{c.Arg<Guid>()}");
        _ids.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        _invoices
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        _payments
            .GetDistinctScopeCandidatesAsync(Arg.Any<CancellationToken>())
            .Returns(new FinanceScopeCandidates([], [], [], []));
        _scope
            .HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        _l[Arg.Any<string>()].Returns("localized");
        _scopeGuard = new FinanceOperationalScopeGuard(_currentUser, _profiles, _scope);
    }

    [Fact]
    public async Task GetSummary_WhenCallerHasNoTenant_FailsUnauthorized()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);
        var handler = new GetVenueMoneySummaryQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
    }

    [Fact]
    public async Task GetSummary_WhenCallerHasOnlyBookingPermission_FailsForbidden()
    {
        _currentUser.HasPermission("finance.receivables.view").Returns(false);
        _currentUser.HasPermission("finance.payments.view").Returns(false);
        _currentUser.HasPermission("booking.view").Returns(true);

        var handler = new GetVenueMoneySummaryQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
    }

    [Fact]
    public async Task GetSummary_WhenCallerHasReceivablesViewPermissionOnly_FailsForbidden()
    {
        _currentUser.HasPermission("finance.receivables.view").Returns(true);
        _currentUser.HasPermission("finance.payments.view").Returns(false);

        var handler = new GetVenueMoneySummaryQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await _analytics
            .DidNotReceive()
            .GetScopedSummaryAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetSummary_WhenCallerHasPaymentsViewPermissionOnly_FailsForbidden()
    {
        _currentUser.HasPermission("finance.receivables.view").Returns(false);
        _currentUser.HasPermission("finance.payments.view").Returns(true);

        var handler = new GetVenueMoneySummaryQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await _analytics
            .DidNotReceive()
            .GetScopedSummaryAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetSummary_WhenCallerHasBothFinancePermissions_Succeeds()
    {
        var expectedItem = new VenueMoneySummaryItem(
            CurrencyCode: "EGP",
            CommercialValue: 5000m,
            Collected: 3500m,
            CollectedToday: 1200m,
            Outstanding: 1500m,
            Refunds: 200m,
            NetCollected: 3300m,
            OpenReceivablesCount: 3,
            PaymentsCount: 5,
            UnallocatedPaymentsCount: 1,
            UnallocatedPaymentsAmount: 500m
        );
        _analytics
            .GetScopedSummaryAsync(
                _tenantId,
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { expectedItem });

        var handler = new GetVenueMoneySummaryQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(new GetVenueMoneySummaryQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Primary);
        Assert.Equal(5000m, result.Value.Primary.CommercialValue);
        Assert.Equal(3500m, result.Value.Primary.Collected);
        Assert.Equal(3300m, result.Value.Primary.NetCollected);
        Assert.Equal(1500m, result.Value.Primary.Outstanding);
    }

    [Fact]
    public async Task GetTrend_ReturnsExpectedBuckets()
    {
        var buckets = new List<VenueMoneyTrendBucket>
        {
            new("2026-10-01", new DateTime(2026, 10, 1), 1000m, 800m, 0m, 800m, "EGP"),
            new("2026-10-02", new DateTime(2026, 10, 2), 1500m, 1200m, 100m, 1100m, "EGP"),
        };

        _analytics
            .GetScopedTrendAsync(
                _tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                "day",
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(buckets);

        var handler = new GetVenueMoneyTrendQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(
            new GetVenueMoneyTrendQuery(Interval: "day"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Buckets.Count);
        Assert.Equal(800m, result.Value.Buckets[0].NetCollected);
        Assert.Equal(1100m, result.Value.Buckets[1].NetCollected);
    }

    [Fact]
    public async Task GetByResource_EncryptsResourceIdsInResponse()
    {
        var rawGuid = Guid.NewGuid();
        var rawItems = new List<VenueMoneyResourcePerformance>
        {
            new(rawGuid.ToString(), 3000m, 2500m, 500m, 4, 3, "EGP"),
        };

        _analytics
            .GetScopedByResourceAsync(
                _tenantId,
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(rawItems);

        var handler = new GetVenueMoneyByResourceQueryHandler(
            _analytics,
            _invoices,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(
            new GetVenueMoneyByResourceQuery(),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal($"enc-{rawGuid}", result.Value.Items[0].ResourceId);
        Assert.Equal(3000m, result.Value.Items[0].CommercialValue);
    }

    [Fact]
    public async Task GetPaymentMethods_ReturnsAuthoritativeBreakdown()
    {
        var items = new List<VenueMoneyPaymentMethodItem>
        {
            new("Cash", 2000m, 4, 66.7m, "EGP"),
            new("Card", 1000m, 2, 33.3m, "EGP"),
        };

        _analytics
            .GetScopedPaymentMethodsAsync(
                _tenantId,
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<FinanceScopeQueryFilter>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(items);

        var handler = new GetVenueMoneyPaymentMethodsQueryHandler(
            _analytics,
            _payments,
            _scopeGuard,
            _currentUser,
            _ids,
            _l
        );

        var result = await handler.Handle(
            new GetVenueMoneyPaymentMethodsQuery(),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal("Cash", result.Value.Items[0].Method);
        Assert.Equal(66.7m, result.Value.Items[0].Percentage);
    }
}
