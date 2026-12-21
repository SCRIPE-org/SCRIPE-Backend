using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;
using Entitlements.Application.Commands.UserSubscriptions.SelfServiceSubscribe;
using Entitlements.Application.Queries.UserSubscriptions.GetCurrentUserSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class CustomerAccountSubscriptionOwnershipTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _account = Guid.NewGuid();
    private readonly ICurrentUser _actor = Substitute.For<ICurrentUser>();
    private readonly IUserSubscriptionRepository _subscriptions =
        Substitute.For<IUserSubscriptionRepository>();
    private readonly ITenantPlanRepository _plans = Substitute.For<ITenantPlanRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICustomerAccountInfoResolver _accounts =
        Substitute.For<ICustomerAccountInfoResolver>();

    public CustomerAccountSubscriptionOwnershipTests()
    {
        _actor.IsAuthenticated.Returns(true);
        _actor.GetClaim("principal_type").Returns("customer_account");
        _actor.Id.Returns(_account);
        _actor.ClaimTenantId.Returns(_tenant);
        _actor.EffectiveTenantId.Returns(_tenant);
        _ids.TryDecrypt("tenant").Returns(_tenant);
        _ids.Encrypt(_account).Returns("customer");
    }

    private GetCurrentUserSubscriptionQueryHandler Current() =>
        new(_subscriptions, _ids, _actor, _accounts);

    private SelfServiceSubscribeCommandHandler Subscribe() =>
        new(
            _actor,
            _subscriptions,
            _plans,
            _ids,
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            NullLogger<SelfServiceSubscribeCommandHandler>.Instance
        );

    [Theory]
    [InlineData("legacy-family")]
    [InlineData("admin")]
    [InlineData("impersonation")]
    [InlineData("anonymous")]
    [InlineData("other-claim")]
    [InlineData("other-context")]
    [InlineData("empty-subject")]
    public async Task SelfServiceRefusesUnboundSessionsBeforeReadingRecords(string mismatch)
    {
        switch (mismatch)
        {
            case "legacy-family":
                _actor.GetClaim("principal_type").Returns("user");
                break;
            case "admin":
                _actor.IsAdmin.Returns(true);
                break;
            case "impersonation":
                _actor.IsImpersonating.Returns(true);
                break;
            case "anonymous":
                _actor.IsAuthenticated.Returns(false);
                break;
            case "other-claim":
                _actor.ClaimTenantId.Returns(Guid.NewGuid());
                break;
            case "other-context":
                _actor.EffectiveTenantId.Returns(Guid.NewGuid());
                break;
            case "empty-subject":
                _actor.Id.Returns(Guid.Empty);
                break;
        }

        var current = await Current().Handle(new("tenant"), default);
        var subscribe = await Subscribe()
            .Handle(new(_tenant, _account, "Plan", "Monthly"), default);

        Assert.True(current.IsFailure);
        Assert.True(subscribe.IsFailure);
        Assert.Empty(_plans.ReceivedCalls());
        Assert.Empty(_subscriptions.ReceivedCalls());
    }

    [Fact]
    public async Task CannotSubscribeAnotherCustomerInSameTenant()
    {
        var result = await Subscribe()
            .Handle(new(_tenant, Guid.NewGuid(), "Plan", "Monthly"), default);
        Assert.True(result.IsFailure);
        Assert.Empty(_plans.ReceivedCalls());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CurrentCannotExposeAnotherOwnersSubscription(bool foreignTenant)
    {
        _subscriptions
            .GetActiveForCustomerAccountAsync(_account, _tenant, default)
            .Returns(
                new UserSubscription
                {
                    UserId = foreignTenant ? _account : Guid.NewGuid(),
                    TenantId = foreignTenant ? Guid.NewGuid() : _tenant,
                }
            );

        var current = await Current().Handle(new("tenant"), default);
        Assert.True(current.IsFailure);
        Assert.Empty(_accounts.ReceivedCalls());
    }

    [Fact]
    public async Task CheckoutNeverReturnsAnotherCustomersPendingId()
    {
        _plans
            .GetByNameAndTenantAsync("Plan", _tenant, default)
            .Returns(
                new TenantPlan
                {
                    TenantId = _tenant,
                    Name = "Plan",
                    AllowMonthly = true,
                }
            );
        _subscriptions
            .GetActiveForCustomerAccountAsync(_account, _tenant, default)
            .Returns((UserSubscription?)null);
        _subscriptions
            .GetPendingForCustomerAccountAsync(_account, _tenant, default)
            .Returns(
                new UserSubscription
                {
                    TenantId = _tenant,
                    UserId = Guid.NewGuid(),
                    Status = UserSubscriptionStatus.PendingPayment,
                }
            );

        var result = await Subscribe().Handle(new(_tenant, _account, "Plan", "Monthly"), default);

        Assert.True(result.IsFailure);
        _ids.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Fact]
    public async Task PendingSubscriptionRemainsVisibleAndReusedByItsOwner()
    {
        var pending = new UserSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant,
            UserId = _account,
            Status = UserSubscriptionStatus.PendingPayment,
        };
        _plans
            .GetByNameAndTenantAsync("Plan", _tenant, default)
            .Returns(
                new TenantPlan
                {
                    TenantId = _tenant,
                    Name = "Plan",
                    AllowMonthly = true,
                }
            );
        _subscriptions
            .GetActiveForCustomerAccountAsync(_account, _tenant, default)
            .Returns((UserSubscription?)null);
        _subscriptions
            .GetPendingForCustomerAccountAsync(_account, _tenant, default)
            .Returns(pending);
        _ids.Encrypt(pending.Id).Returns("pending");

        var current = await Current().Handle(new("tenant"), default);
        var subscribe = await Subscribe()
            .Handle(new(_tenant, _account, "Plan", "Monthly"), default);

        Assert.True(current.IsSuccess);
        Assert.Equal("customer", current.Value!.UserId);
        Assert.Equal("pending", current.Value.Id);
        Assert.True(subscribe.IsSuccess);
        Assert.Equal("pending", subscribe.Value);
    }

    [Fact]
    public void AssignmentWebhookKeepsItsReflectedUserIdField()
    {
        var command = typeof(CreateUserSubscriptionCommand);
        Assert.NotNull(command.GetProperty("UserId"));
        Assert.Null(command.GetProperty("CustomerAccountId"));
    }
}
