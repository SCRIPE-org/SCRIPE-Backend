using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// F-28: CreateCustomerAccountSubscriptionCommandHandler assigned CustomerAccountId from a decrypted
/// client value with no existence/tenant-membership check -- a foreign tenant's
/// real user (or a nonexistent id) could be linked into this tenant's
/// subscription data. Fixed by validating via the existing ICustomerAccountReader
/// cross-module adapter (same one CreateContactCommandHandler already uses, F-18b).
/// This handler had zero prior test coverage.
/// </summary>
public sealed class CreateCustomerAccountSubscriptionCommandHandlerTests
{
    private readonly ICustomerAccountSubscriptionRepository _subs;
    private readonly ITenantPlanRepository _plans;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly IPublisher _publisher;
    private readonly CreateCustomerAccountSubscriptionCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid CustomerAccountId = Guid.NewGuid();
    private static readonly Guid PlanId = Guid.NewGuid();

    public CreateCustomerAccountSubscriptionCommandHandlerTests()
    {
        _subs = Substitute.For<ICustomerAccountSubscriptionRepository>();
        _plans = Substitute.For<ITenantPlanRepository>();
        _customerAccountReader = Substitute.For<ICustomerAccountReader>();
        _enc = Substitute.For<IIdEncryptionService>();
        _uow = Substitute.For<IEntitlementsUnitOfWork>();
        _l = Substitute.For<ILocalizer>();
        _publisher = Substitute.For<IPublisher>();
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _enc.TryDecrypt("tenant-id").Returns(TenantId);
        _enc.TryDecrypt("user-id").Returns(CustomerAccountId);
        _enc.TryDecrypt("plan-id").Returns(PlanId);
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());

        _plans
            .GetByIdAsync(PlanId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = PlanId,
                    TenantId = TenantId,
                    Name = "Plan",
                    IsActive = true,
                    AllowMonthly = true,
                    CurrentVersion = 1,
                }
            );
        _subs.CountActiveByPlanAsync(PlanId, Arg.Any<CancellationToken>()).Returns(0);
        _subs
            .GetActiveForCustomerAccountAsync(CustomerAccountId, TenantId, Arg.Any<CancellationToken>())
            .Returns((CustomerAccountSubscription?)null);

        _handler = new CreateCustomerAccountSubscriptionCommandHandler(
            _subs,
            _plans,
            _customerAccountReader,
            _enc,
            _uow,
            _l,
            _publisher
        );
    }

    private static CreateCustomerAccountSubscriptionCommand BuildCommand() =>
        new(
            TenantId: "tenant-id",
            CustomerAccountId: "user-id",
            TenantPlanId: "plan-id",
            BillingCycle: "Monthly",
            IsAutoRenew: true,
            Notes: null,
            PromotionCode: null
        );

    [Fact]
    public async Task Handle_UserOwnedBySameTenant_SubscriptionCreated()
    {
        _customerAccountReader
            .GetByIdAsync(TenantId, CustomerAccountId, Arg.Any<CancellationToken>())
            .Returns(new CustomerAccountSummary(CustomerAccountId, TenantId, "user1", "user1@test.com"));

        CustomerAccountSubscription? added = null;
        await _subs.AddAsync(
            Arg.Do<CustomerAccountSubscription>(s => added = s),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        added.Should().NotBeNull();
        added!.CustomerAccountId.Should().Be(CustomerAccountId);
        added.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public async Task Handle_UserReaderRejectsReference_ReturnsNotFound_SubscriptionNotCreated()
    {
        // ICustomerAccountReader is enumeration-safe by design: a foreign-tenant user and a
        // nonexistent one both surface as the identical failure -- so a single
        // rejection case covers both scenarios from this handler's perspective.
        _customerAccountReader
            .GetByIdAsync(TenantId, CustomerAccountId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found."));

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _subs
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccountSubscription>(), Arg.Any<CancellationToken>());
    }
}
