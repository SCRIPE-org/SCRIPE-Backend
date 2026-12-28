using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class SubscriptionLifecycleTests
{
    private static readonly Guid TenantId = new("be6415fe-b7ea-4caa-9db1-c0a31ae74090");
    private static readonly Guid CustomerId = new("135ab950-7672-4212-8577-4a506fdbbad4");
    private static readonly Guid SubscriptionId = new("23e87f80-17ea-4b28-bd39-7e4d0c34b487");
    private static readonly Guid PlanId = new("83171ba2-3444-4d2a-941a-ab64acd892e1");
    private static readonly DateTime Started = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly ICustomerAccountSubscriptionRepository _subscriptions =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
    private readonly ITenantPlanRepository _plans = Substitute.For<ITenantPlanRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _work = Substitute.For<IEntitlementsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly CustomerAccountSubscription _existing = new()
    {
        Id = SubscriptionId,
        TenantId = TenantId,
        CustomerAccountId = CustomerId,
        TenantPlanId = PlanId,
        TenantPlanVersionNumber = 3,
        StartedAt = Started,
        OriginalPrice = 50m,
        PaymentMethod = "manual",
        IsAutoRenew = false,
        Status = CustomerAccountSubscriptionStatus.Active,
    };

    private readonly TenantPlan _lower = new()
    {
        Id = new Guid("5878f240-845e-42d0-b4dc-ed1878979cd4"),
        TenantId = TenantId,
        Name = "Basic",
        Status = PlanStatus.Published,
        TierLevel = 1,
        MaxSubscribers = 2,
        AllowMonthly = true,
    };

    public SubscriptionLifecycleTests()
    {
        _existing.TenantPlan = new TenantPlan
        {
            Id = PlanId,
            TenantId = TenantId,
            Name = "Standard",
            Status = PlanStatus.Published,
            TierLevel = 2,
            AllowMonthly = true,
            AllowYearly = false,
        };
        _ids.TryDecrypt("tenant").Returns(TenantId);
        _ids.TryDecrypt("current").Returns(SubscriptionId);
        _ids.TryDecrypt("lower").Returns(_lower.Id);
        _subscriptions.GetByIdAsync(SubscriptionId, CancellationToken.None).Returns(_existing);
        _plans.GetWithFeaturesAndPricesAsync(PlanId, default).Returns(_existing.TenantPlan);
        _plans.GetByIdAsync(_lower.Id, CancellationToken.None).Returns(_lower);
        _localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        _localizer.NotFound(Arg.Any<string>()).Returns("Not found");
    }

    [Fact]
    public async Task TenantStatusReflectsGraceAndRecoveryAfterInvalidation()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new FeatureCache(memory, NullLogger<FeatureCache>.Instance);
        var rows = Substitute.For<ISubscriptionRepository>();
        var provider = new SubscriptionStatusProvider(
            rows,
            Substitute.For<IEditionRepository>(),
            cache
        );
        var edition = new Edition
        {
            Id = PlanId,
            Name = "Team",
            GracePeriodDays = 10,
        };
        var now = DateTime.UtcNow;

        // Supply separate producer snapshots. The provider projects status, it does not grant access.
        async Task Check(SubscriptionStatus status, int? daysLeft, string? expectedPhase)
        {
            DateTime? cutoff = daysLeft.HasValue ? now.AddDays(daysLeft.Value) : null;
            var snapshot = new TenantSubscription
            {
                TenantId = TenantId,
                EditionId = edition.Id,
                Edition = edition,
                Status = status,
                StartDate = Started,
                TrialEndsAt = status == SubscriptionStatus.Trialing ? now.AddDays(1) : null,
                GracePeriodEndsAt = cutoff,
            };
            rows.GetAllForTenantAsync(TenantId, default).Returns(new[] { snapshot });
            cache.InvalidateTenant(TenantId);

            var info = await provider.GetTenantSubscriptionInfoAsync(TenantId);

            Assert.NotNull(info);
            Assert.Equal(status.ToString(), info.Status);
            Assert.Equal(expectedPhase, info.GracePhase);
            Assert.Equal(cutoff, info.GracePeriodEndsAt);
        }

        // Stay at least a day away from each time threshold.
        await Check(SubscriptionStatus.Trialing, null, null);
        await Check(SubscriptionStatus.PastDue, 8, "Warning");
        await Check(SubscriptionStatus.PastDue, 3, "Reduced");
        await Check(SubscriptionStatus.PastDue, 1, "Fallback");
        await Check(SubscriptionStatus.PastDue, -1, "Expired");
        await Check(SubscriptionStatus.Active, null, null);
    }

    [Fact]
    public async Task ManualRenewalExtendsFromPaidThroughDateAndPreservesPurchase()
    {
        var paidThrough = DateTime.UtcNow.Date.AddMonths(1);
        _existing.ExpiresAt = paidThrough;

        var result = await Renewal().Handle(new("current", "tenant"), default);

        Assert.True(result.IsSuccess);
        AssertPurchaseUnchanged();
        Assert.Equal(CustomerAccountSubscriptionStatus.Active, _existing.Status);
        Assert.Equal(paidThrough.AddMonths(1), _existing.ExpiresAt);
        _subscriptions.Received(1).Update(_existing);
        await _subscriptions
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        await _work.Received(1).SaveChangesAsync(default);
        var notification = Assert.IsType<
            DomainEventNotification<CustomerAccountSubscriptionRenewedEvent>
        >(Assert.Single(_publisher.ReceivedCalls()).GetArguments()[0]);
        Assert.Equal(SubscriptionId, notification.Event.SubscriptionId);
        Assert.Equal(CustomerId, notification.Event.CustomerAccountId);
        Assert.Equal(TenantId, notification.Event.TenantId);
        Assert.Equal(paidThrough.AddMonths(1), notification.Event.NewExpiresAt);
        Assert.False(notification.Event.IsAutoRenew);
    }

    [Theory]
    [InlineData(CustomerAccountSubscriptionStatus.Expired)]
    [InlineData(CustomerAccountSubscriptionStatus.Cancelled)]
    public async Task ManualRenewalCannotReviveClosedPurchase(
        CustomerAccountSubscriptionStatus status
    )
    {
        _existing.Status = status;
        _existing.ExpiresAt = Started.AddMonths(1);

        var result = await Renewal().Handle(new("current", "tenant"), default);

        Assert.True(result.IsFailure);
        Assert.Equal(status, _existing.Status);
        Assert.Equal(Started.AddMonths(1), _existing.ExpiresAt);
        AssertPurchaseUnchanged();
        await AssertNoWrites();
    }

    [Fact]
    public async Task LowerTierCancelsOriginalAndLinksReplacementForSameCustomer()
    {
        _subscriptions.CountActiveByPlanAsync(_lower.Id, default).Returns(1);
        CustomerAccountSubscription? added = null;
        _subscriptions
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), default)
            .Returns(call => added = call.Arg<CustomerAccountSubscription>());
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));

        var result = await ChangePlan()
            .Handle(new("current", "tenant", "lower", "Monthly"), default);

        Assert.True(result.IsSuccess);
        AssertPurchaseUnchanged();
        Assert.Equal(CustomerAccountSubscriptionStatus.Cancelled, _existing.Status);
        Assert.NotNull(_existing.CancelledAt);
        Assert.NotNull(added);
        Assert.NotEqual(Guid.Empty, added.Id);
        Assert.NotEqual(SubscriptionId, added.Id);
        Assert.Equal(added.Id.ToString("N"), result.Value);
        Assert.Equal(CustomerId, added.CustomerAccountId);
        Assert.Equal(TenantId, added.TenantId);
        Assert.Equal(_lower.Id, added.TenantPlanId);
        Assert.Equal(CustomerAccountSubscriptionStatus.Active, added.Status);
        _subscriptions.Received(1).Update(_existing);
        _subscriptions.DidNotReceive().Delete(Arg.Any<CustomerAccountSubscription>());
        await _subscriptions.Received(1).AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        await _work.Received(1).SaveChangesAsync(default);
        var notification = Assert.IsType<
            DomainEventNotification<CustomerAccountSubscriptionPlanChangedEvent>
        >(Assert.Single(_publisher.ReceivedCalls()).GetArguments()[0]);
        Assert.Equal(SubscriptionId, notification.Event.OldSubscriptionId);
        Assert.Equal(added.Id, notification.Event.NewSubscriptionId);
        Assert.Equal(CustomerId, notification.Event.CustomerAccountId);
        Assert.Equal(TenantId, notification.Event.TenantId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignOrFullLowerTierLeavesOriginalUntouched(bool foreignTenant)
    {
        if (foreignTenant)
            _lower.TenantId = new Guid("decf74c7-d37e-489f-9ee9-b7159e097402");
        _subscriptions.CountActiveByPlanAsync(_lower.Id, default).Returns(foreignTenant ? 0 : 2);

        var result = await ChangePlan()
            .Handle(new("current", "tenant", "lower", "Monthly"), default);

        Assert.True(result.IsFailure);
        AssertPurchaseUnchanged();
        Assert.Equal(CustomerAccountSubscriptionStatus.Active, _existing.Status);
        Assert.Null(_existing.CancelledAt);
        await _subscriptions
            .Received(foreignTenant ? 0 : 1)
            .CountActiveByPlanAsync(_lower.Id, default);
        await AssertNoWrites();
    }

    private RenewCustomerAccountSubscriptionCommandHandler Renewal() =>
        new(_subscriptions, _plans, _ids, _work, _localizer, _publisher);

    private ChangeCustomerAccountPlanCommandHandler ChangePlan() =>
        new(_subscriptions, _plans, _ids, _work, _localizer, _publisher);

    private void AssertPurchaseUnchanged()
    {
        Assert.Equal(SubscriptionId, _existing.Id);
        Assert.Equal(TenantId, _existing.TenantId);
        Assert.Equal(CustomerId, _existing.CustomerAccountId);
        Assert.Equal(PlanId, _existing.TenantPlanId);
        Assert.Equal(3, _existing.TenantPlanVersionNumber);
        Assert.Equal(50m, _existing.OriginalPrice);
        Assert.Equal(Started, _existing.StartedAt);
        Assert.False(_existing.IsDeleted);
    }

    private async Task AssertNoWrites()
    {
        _subscriptions.DidNotReceive().Update(Arg.Any<CustomerAccountSubscription>());
        _subscriptions.DidNotReceive().Delete(Arg.Any<CustomerAccountSubscription>());
        await _subscriptions
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        Assert.Empty(_work.ReceivedCalls());
        Assert.Empty(_publisher.ReceivedCalls());
    }
}
