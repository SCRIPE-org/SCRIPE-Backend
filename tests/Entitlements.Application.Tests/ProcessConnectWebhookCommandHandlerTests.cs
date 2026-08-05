using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Tests for ProcessConnectWebhookCommandHandler's payout.paid path.
/// payout.paid accumulates a running total (TotalPayoutsAmount/TotalPayoutsCount) instead
/// of upserting a record by business key, so — unlike an upsert — a Stripe redelivery of
/// the same event must be rejected outright via StripeEventLog, or the total double-counts.
/// </summary>
public class ProcessConnectWebhookCommandHandlerTests
{
    private const string StripeEventId = "evt_payout_test_1";
    private const string ConnectedAccountId = "acct_test123";

    private readonly ITenantStripeAccountRepository _accountRepo = Substitute.For<ITenantStripeAccountRepository>();
    private readonly IPlatformCommissionRepository _commissionRepo = Substitute.For<IPlatformCommissionRepository>();
    private readonly IConnectPlatformSettingsRepository _settingsRepo = Substitute.For<IConnectPlatformSettingsRepository>();
    private readonly IUserSubscriptionRepository _userSubRepo = Substitute.For<IUserSubscriptionRepository>();
    private readonly IStripeEventLogRepository _stripeEventLogRepo = Substitute.For<IStripeEventLogRepository>();
    private readonly IStripeConnectService _connectService = Substitute.For<IStripeConnectService>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger =
        Substitute.For<ILogger<ProcessConnectWebhookCommandHandler>>();

    private readonly ProcessConnectWebhookCommandHandler _sut;

    public ProcessConnectWebhookCommandHandlerTests()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        _sut = new ProcessConnectWebhookCommandHandler(
            _accountRepo,
            _commissionRepo,
            _settingsRepo,
            _userSubRepo,
            _stripeEventLogRepo,
            _connectService,
            _enc,
            _unitOfWork,
            _publisher,
            _localizer,
            _logger);
    }

    [Fact]
    public async Task HandlePayoutPaid_FirstDelivery_AccumulatesTotalsAndRecordsEvent()
    {
        var accountId = Guid.NewGuid();
        var account = new TenantStripeAccount
        {
            Id = accountId,
            TenantId = Guid.NewGuid(),
            StripeAccountId = ConnectedAccountId,
            TotalPayoutsAmount = 100m,
            TotalPayoutsCount = 2,
        };

        _connectService.VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(false);
        _accountRepo.GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(account);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        account.TotalPayoutsAmount.Should().Be(150m); // 100 + (5000 cents / 100)
        account.TotalPayoutsCount.Should().Be(3);
        _accountRepo.Received(1).Update(account);
        await _stripeEventLogRepo.Received(1).AddAsync(
            Arg.Is<StripeEventLog>(e =>
                e.StripeEventId == StripeEventId &&
                e.EventType == "payout.paid" &&
                e.Status == "Completed"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandlePayoutPaid_DuplicateDelivery_ReturnsSuccessWithoutSideEffects()
    {
        _connectService.VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _accountRepo.DidNotReceive()
            .GetByStripeAccountIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _accountRepo.DidNotReceive().Update(Arg.Any<TenantStripeAccount>());
        await _stripeEventLogRepo.DidNotReceive()
            .AddAsync(Arg.Any<StripeEventLog>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandlePayoutPaid_RedeliveredEvent_DoesNotDoubleCountThePayout()
    {
        // Simulates Stripe's at-least-once redelivery of the identical payout.paid event:
        // same StripeEventId, two independent Handle() calls. The second call must observe
        // the StripeEventLog row the first call wrote and skip reprocessing entirely.
        var accountId = Guid.NewGuid();
        var account = new TenantStripeAccount
        {
            Id = accountId,
            TenantId = Guid.NewGuid(),
            StripeAccountId = ConnectedAccountId,
            TotalPayoutsAmount = 0m,
            TotalPayoutsCount = 0,
        };

        _connectService.VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _accountRepo.GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(account);

        // First delivery: no StripeEventLog row exists yet.
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(false);
        var first = await _sut.Handle(new ProcessConnectWebhookCommand("{}", "sig"), CancellationToken.None);

        // Redelivery: the row the first call wrote is now visible.
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(true);
        var second = await _sut.Handle(new ProcessConnectWebhookCommand("{}", "sig"), CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        account.TotalPayoutsAmount.Should().Be(50m); // 5000 cents, counted exactly once
        account.TotalPayoutsCount.Should().Be(1);
        await _stripeEventLogRepo.Received(1)
            .AddAsync(Arg.Any<StripeEventLog>(), Arg.Any<CancellationToken>());
    }

    private static ConnectWebhookEvent CreateWebhookEvent() => new(
        EventId: StripeEventId,
        EventType: "payout.paid",
        AccountId: ConnectedAccountId,
        AccountUpdate: null,
        PayoutEvent: new ConnectPayoutEvent(ConnectedAccountId, 5000m),
        PaymentIntentEvent: null);
}
