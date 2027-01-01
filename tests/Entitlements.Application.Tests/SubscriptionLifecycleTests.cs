using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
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

            info.Should().NotBeNull();
            info!.Status.Should().Be(status.ToString());
            info.GracePhase.Should().Be(expectedPhase);
            info.GracePeriodEndsAt.Should().Be(cutoff);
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

        result.IsSuccess.Should().BeTrue();
        AssertPurchaseUnchanged();
        _existing.Status.Should().Be(CustomerAccountSubscriptionStatus.Active);
        _existing.ExpiresAt.Should().Be(paidThrough.AddMonths(1));
        _subscriptions.Received(1).Update(_existing);
        await _subscriptions
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        await _work.Received(1).SaveChangesAsync(default);
        var calls = _publisher.ReceivedCalls().ToArray();
        calls.Should().ContainSingle();
        var published = calls.Single().GetArguments()[0];
        published
            .Should()
            .BeOfType<DomainEventNotification<CustomerAccountSubscriptionRenewedEvent>>();
        var notification =
            (DomainEventNotification<CustomerAccountSubscriptionRenewedEvent>)published!;
        notification.Event.SubscriptionId.Should().Be(SubscriptionId);
        notification.Event.CustomerAccountId.Should().Be(CustomerId);
        notification.Event.TenantId.Should().Be(TenantId);
        notification.Event.NewExpiresAt.Should().Be(paidThrough.AddMonths(1));
        notification.Event.IsAutoRenew.Should().BeFalse();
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

        result.IsFailure.Should().BeTrue();
        _existing.Status.Should().Be(status);
        _existing.ExpiresAt.Should().Be(Started.AddMonths(1));
        AssertPurchaseUnchanged();
        await AssertNoWrites();
    }

    [Theory]
    [InlineData(CustomerAccountSubscriptionStatus.Expired)]
    [InlineData(CustomerAccountSubscriptionStatus.Cancelled)]
    public async Task ChangePlanCannotMutateOrReplaceClosedPurchase(
        CustomerAccountSubscriptionStatus status
    )
    {
        var originalExpiry = Started.AddMonths(1);
        DateTime? originalCancelledAt =
            status == CustomerAccountSubscriptionStatus.Cancelled
                ? Started.AddDays(10)
                : null;
        var originalModifiedAt = Started.AddDays(10);
        const string originalNotes = "Closed subscription history";

        _existing.Status = status;
        _existing.ExpiresAt = originalExpiry;
        _existing.CancelledAt = originalCancelledAt;
        _existing.ModifiedAt = originalModifiedAt;
        _existing.Notes = originalNotes;

        var result = await ChangePlan()
            .Handle(
                new("current", "tenant", "lower", "Monthly", "Attempted change after close"),
                default
            );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        result
            .Error.Message.Should()
            .Be(
                status == CustomerAccountSubscriptionStatus.Cancelled
                    ? "subscription.alreadyCanceled"
                    : "subscription.expired"
            );
        _existing.Status.Should().Be(status);
        _existing.ExpiresAt.Should().Be(originalExpiry);
        _existing.CancelledAt.Should().Be(originalCancelledAt);
        _existing.ModifiedAt.Should().Be(originalModifiedAt);
        _existing.Notes.Should().Be(originalNotes);
        _existing.IsAutoRenew.Should().BeFalse();
        AssertPurchaseUnchanged();
        await _plans.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _subscriptions
            .DidNotReceive()
            .CountActiveByPlanAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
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

        result.IsSuccess.Should().BeTrue();
        AssertPurchaseUnchanged();
        _existing.Status.Should().Be(CustomerAccountSubscriptionStatus.Cancelled);
        _existing.CancelledAt.Should().NotBeNull();
        added.Should().NotBeNull();
        added!.Id.Should().NotBe(Guid.Empty);
        added.Id.Should().NotBe(SubscriptionId);
        result.Value.Should().Be(added.Id.ToString("N"));
        added.CustomerAccountId.Should().Be(CustomerId);
        added.TenantId.Should().Be(TenantId);
        added.TenantPlanId.Should().Be(_lower.Id);
        added.Status.Should().Be(CustomerAccountSubscriptionStatus.Active);
        _subscriptions.Received(1).Update(_existing);
        _subscriptions.DidNotReceive().Delete(Arg.Any<CustomerAccountSubscription>());
        await _subscriptions.Received(1).AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        await _work.Received(1).SaveChangesAsync(default);
        var calls = _publisher.ReceivedCalls().ToArray();
        calls.Should().ContainSingle();
        var published = calls.Single().GetArguments()[0];
        published
            .Should()
            .BeOfType<DomainEventNotification<CustomerAccountSubscriptionPlanChangedEvent>>();
        var notification =
            (DomainEventNotification<CustomerAccountSubscriptionPlanChangedEvent>)published!;
        notification.Event.OldSubscriptionId.Should().Be(SubscriptionId);
        notification.Event.NewSubscriptionId.Should().Be(added.Id);
        notification.Event.CustomerAccountId.Should().Be(CustomerId);
        notification.Event.TenantId.Should().Be(TenantId);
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

        result.IsFailure.Should().BeTrue();
        AssertPurchaseUnchanged();
        _existing.Status.Should().Be(CustomerAccountSubscriptionStatus.Active);
        _existing.CancelledAt.Should().BeNull();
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
        _existing.Id.Should().Be(SubscriptionId);
        _existing.TenantId.Should().Be(TenantId);
        _existing.CustomerAccountId.Should().Be(CustomerId);
        _existing.TenantPlanId.Should().Be(PlanId);
        _existing.TenantPlanVersionNumber.Should().Be(3);
        _existing.OriginalPrice.Should().Be(50m);
        _existing.StartedAt.Should().Be(Started);
        _existing.IsDeleted.Should().BeFalse();
    }

    private async Task AssertNoWrites()
    {
        _subscriptions.DidNotReceive().Update(Arg.Any<CustomerAccountSubscription>());
        _subscriptions.DidNotReceive().Delete(Arg.Any<CustomerAccountSubscription>());
        await _subscriptions
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), default);
        _work.ReceivedCalls().Should().BeEmpty();
        _publisher.ReceivedCalls().Should().BeEmpty();
    }
}
