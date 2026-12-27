using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// ChangeCustomerAccountPlanCommandHandler previously created the new subscription on the
/// destination plan with zero seat-limit check -- unlike its siblings
/// (CreateCustomerAccountSubscriptionCommandHandler, SelfServiceSubscribeCommandHandler),
/// which at least count-then-insert against MaxUsers/MaxSubscribers. This made a
/// plan change the one deterministic (not just racy) way to push a plan over its
/// seat cap. Fixed by mirroring the identical check onto the destination plan.
/// This handler had zero prior test coverage.
/// </summary>
public sealed class ChangeCustomerAccountPlanCommandHandlerTests
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;
    private readonly ChangeCustomerAccountPlanCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid CustomerAccountId = Guid.NewGuid();
    private static readonly Guid CurrentSubId = Guid.NewGuid();
    private static readonly Guid CurrentPlanId = Guid.NewGuid();
    private static readonly Guid NewPlanId = Guid.NewGuid();

    public ChangeCustomerAccountPlanCommandHandlerTests()
    {
        _subs = Substitute.For<ICustomerAccountSubscriptionRepository>();
        _plans = Substitute.For<ITenantPlanRepository>();
        _enc = Substitute.For<IIdEncryptionService>();
        _uow = Substitute.For<IEntitlementsUnitOfWork>();
        _l = Substitute.For<ILocalizer>();
        _publisher = Substitute.For<IPublisher>();
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _enc.TryDecrypt("current-sub-id").Returns(CurrentSubId);
        _enc.TryDecrypt("tenant-id").Returns(TenantId);
        _enc.TryDecrypt("new-plan-id").Returns(NewPlanId);
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());

        _subs
            .GetByIdAsync(CurrentSubId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccountSubscription
                {
                    Id = CurrentSubId,
                    TenantId = TenantId,
                    CustomerAccountId = CustomerAccountId,
                    TenantPlanId = CurrentPlanId,
                    Status = CustomerAccountSubscriptionStatus.Active,
                }
            );

        _plans
            .GetByIdAsync(NewPlanId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = NewPlanId,
                    TenantId = TenantId,
                    Name = "New Plan",
                    IsActive = true,
                    AllowMonthly = true,
                    MaxUsers = 5,
                }
            );

        _handler = new ChangeCustomerAccountPlanCommandHandler(_subs, _plans, _enc, _uow, _l, _publisher);
    }

    private static ChangeCustomerAccountPlanCommand BuildCommand() =>
        new(
            CurrentSubscriptionId: "current-sub-id",
            TenantId: "tenant-id",
            NewTenantPlanId: "new-plan-id",
            BillingCycle: "Monthly",
            Reason: null
        );

    [Fact]
    public async Task Handle_DestinationPlanAtMaxUsers_ReturnsConflict_SubscriptionNotCreated()
    {
        _subs.CountActiveByPlanAsync(NewPlanId, Arg.Any<CancellationToken>()).Returns(5);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _subs
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DestinationPlanUnderMaxUsers_SubscriptionCreated()
    {
        _subs.CountActiveByPlanAsync(NewPlanId, Arg.Any<CancellationToken>()).Returns(4);

        CustomerAccountSubscription? added = null;
        await _subs.AddAsync(
            Arg.Do<CustomerAccountSubscription>(s => added = s),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.TenantPlanId.Should().Be(NewPlanId);
    }

    [Fact]
    public async Task Handle_DestinationPlanHasNoMaxUsers_SkipsQuotaCheck_SubscriptionCreated()
    {
        _plans
            .GetByIdAsync(NewPlanId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = NewPlanId,
                    TenantId = TenantId,
                    Name = "Unlimited Plan",
                    IsActive = true,
                    AllowMonthly = true,
                    MaxUsers = 0,
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _subs
            .DidNotReceive()
            .CountActiveByPlanAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
