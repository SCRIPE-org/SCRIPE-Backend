using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.SelfServiceSubscribe;
using Entitlements.Application.Queries.CustomerAccountSubscriptions.GetCurrentCustomerAccountSubscription;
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
    private readonly ICustomerAccountSubscriptionRepository _subscriptions =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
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

    private GetCurrentCustomerAccountSubscriptionQueryHandler Current() =>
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
    [InlineData("user")]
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
            case "user":
                _actor.IsOperationalUser.Returns(true);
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
                new CustomerAccountSubscription
                {
                    CustomerAccountId = foreignTenant ? _account : Guid.NewGuid(),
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
            .Returns((CustomerAccountSubscription?)null);
        _subscriptions
            .GetPendingForCustomerAccountAsync(_account, _tenant, default)
            .Returns(
                new CustomerAccountSubscription
                {
                    TenantId = _tenant,
                    CustomerAccountId = Guid.NewGuid(),
                    Status = CustomerAccountSubscriptionStatus.PendingPayment,
                }
            );

        var result = await Subscribe().Handle(new(_tenant, _account, "Plan", "Monthly"), default);

        Assert.True(result.IsFailure);
        _ids.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }

    [Fact]
    public async Task PendingSubscriptionRemainsVisibleAndReusedByItsOwner()
    {
        var pending = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant,
            CustomerAccountId = _account,
            Status = CustomerAccountSubscriptionStatus.PendingPayment,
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
            .Returns((CustomerAccountSubscription?)null);
        _subscriptions
            .GetPendingForCustomerAccountAsync(_account, _tenant, default)
            .Returns(pending);
        _ids.Encrypt(pending.Id).Returns("pending");

        var current = await Current().Handle(new("tenant"), default);
        var subscribe = await Subscribe()
            .Handle(new(_tenant, _account, "Plan", "Monthly"), default);

        Assert.True(current.IsSuccess);
        Assert.Equal("customer", current.Value!.CustomerAccountId);
        Assert.Equal("pending", current.Value.Id);
        Assert.True(subscribe.IsSuccess);
        Assert.Equal("pending", subscribe.Value);
    }

    [Fact]
    public async Task AssignmentWebhook_UsesOnlyTheCustomerAccountKey_AndDispatchesOnce()
    {
        var operatorId = Guid.NewGuid();
        _actor.Id.Returns(operatorId);
        _actor.GetClaim("principal_type").Returns("user");
        _actor.TenantId.Returns(_tenant);
        var service = Substitute.For<IWebhookService>();
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IWebhookService)).Returns(service);
        var behavior = new WebhookDispatchBehavior<
            CreateCustomerAccountSubscriptionCommand,
            Result<string>
        >(
            services,
            _actor,
            _ids,
            NullLogger<
                WebhookDispatchBehavior<CreateCustomerAccountSubscriptionCommand, Result<string>>
            >.Instance
        );
        var command = new CreateCustomerAccountSubscriptionCommand(
            "tenant",
            "customer",
            "plan",
            "Monthly",
            false,
            null,
            null
        );
        Result<string> success = "subscription";
        using var cancellation = new CancellationTokenSource();
        await behavior.Handle(command, () => Task.FromResult(success), cancellation.Token);
        var call = Assert.Single(service.ReceivedCalls());
        Assert.Equal(nameof(IWebhookService.DispatchAsync), call.GetMethodInfo().Name);
        var args = call.GetArguments();
        Assert.Equal("customer_account_subscription.created", args[0]);
        var payload = Assert.IsType<Dictionary<string, object?>>(args[1]);
        Assert.Equal(args[0], payload["event"]);
        Assert.Equal("customer", payload["customerAccountId"]);
        Assert.DoesNotContain("userId", payload.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.Equal("subscription", payload["resultId"]);
        Assert.Equal(_tenant.ToString(), payload["tenantId"]);
        Assert.Equal(_tenant, args[2]);
        Assert.Equal(cancellation.Token, args[3]);
        Assert.Equal(operatorId.ToString(), payload["actorId"]);
        Assert.Equal(_tenant.ToString(), payload["actorTenantId"]);

        service.ClearReceivedCalls();
        await behavior.Handle(
            command,
            () => Task.FromResult(success.WithIdempotentReplay()),
            cancellation.Token
        );
        Result<string> rejected = Error.NotFound("account", "Account not found");
        await behavior.Handle(command, () => Task.FromResult(rejected), cancellation.Token);
        Assert.Empty(service.ReceivedCalls());
    }
}
