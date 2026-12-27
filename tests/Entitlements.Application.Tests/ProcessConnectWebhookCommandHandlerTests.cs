using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Connect.ProcessConnectWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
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

    private readonly ITenantStripeAccountRepository _accountRepo =
        Substitute.For<ITenantStripeAccountRepository>();
    private readonly IPlatformCommissionRepository _commissionRepo =
        Substitute.For<IPlatformCommissionRepository>();
    private readonly IConnectCommissionRateResolver _rateResolver =
        Substitute.For<IConnectCommissionRateResolver>();
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
    private readonly IStripeEventLogRepository _stripeEventLogRepo =
        Substitute.For<IStripeEventLogRepository>();
    private readonly IStripeConnectService _connectService =
        Substitute.For<IStripeConnectService>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger = Substitute.For<
        ILogger<ProcessConnectWebhookCommandHandler>
    >();

    private readonly ProcessConnectWebhookCommandHandler _sut;

    public ProcessConnectWebhookCommandHandlerTests()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        _sut = new ProcessConnectWebhookCommandHandler(
            _accountRepo,
            _commissionRepo,
            _rateResolver,
            _userSubRepo,
            _stripeEventLogRepo,
            _connectService,
            _enc,
            _unitOfWork,
            _publisher,
            _localizer,
            _logger
        );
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

        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(false);
        _accountRepo
            .GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        account.TotalPayoutsAmount.Should().Be(150m); // 100 + (5000 cents / 100)
        account.TotalPayoutsCount.Should().Be(3);
        _accountRepo.Received(1).Update(account);
        await _stripeEventLogRepo
            .Received(1)
            .AddAsync(
                Arg.Is<StripeEventLog>(e =>
                    e.StripeEventId == StripeEventId
                    && e.EventType == "payout.paid"
                    && e.Status == "Completed"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandlePayoutPaid_DuplicateDelivery_ReturnsSuccessWithoutSideEffects()
    {
        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _accountRepo
            .DidNotReceive()
            .GetByStripeAccountIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        _accountRepo.DidNotReceive().Update(Arg.Any<TenantStripeAccount>());
        await _stripeEventLogRepo
            .DidNotReceive()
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

        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(CreateWebhookEvent());
        _accountRepo
            .GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);

        // First delivery: no StripeEventLog row exists yet.
        _stripeEventLogRepo
            .ExistsAsync(StripeEventId, Arg.Any<CancellationToken>())
            .Returns(false);
        var first = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        // Redelivery: the row the first call wrote is now visible.
        _stripeEventLogRepo.ExistsAsync(StripeEventId, Arg.Any<CancellationToken>()).Returns(true);
        var second = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        account.TotalPayoutsAmount.Should().Be(50m); // 5000 cents, counted exactly once
        account.TotalPayoutsCount.Should().Be(1);
        await _stripeEventLogRepo
            .Received(1)
            .AddAsync(Arg.Any<StripeEventLog>(), Arg.Any<CancellationToken>());
    }

    private static ConnectWebhookEvent CreateWebhookEvent() =>
        new(
            EventId: StripeEventId,
            EventType: "payout.paid",
            AccountId: ConnectedAccountId,
            AccountUpdate: null,
            PayoutEvent: new ConnectPayoutEvent(ConnectedAccountId, 5000m),
            PaymentIntentEvent: null
        );
}

/// <summary>
/// Tests for ProcessConnectWebhookCommandHandler's payment_intent.succeeded path.
/// Regression coverage for two bugs found while documenting Billing &amp; Entitlements:
///   1. PlatformCommission.CustomerAccountSubscriptionId is a required FK — the handler must never
///      construct a commission with an unset (Guid.Empty) value, or SaveChangesAsync throws
///      a foreign-key violation for every real Connect payment.
///   2. The commission rate must come from the shared 3-level resolver (tenant override →
///      edition → global settings → fallback), not a hand-rolled 2-level chain that skips
///      the edition level and can disagree with what GetConnectAccountQueryHandler reports.
/// </summary>
public class ProcessConnectWebhookCommandHandlerPaymentIntentTests
{
    private const string ConnectedAccountId = "acct_test123";

    private readonly ITenantStripeAccountRepository _accountRepo =
        Substitute.For<ITenantStripeAccountRepository>();
    private readonly IPlatformCommissionRepository _commissionRepo =
        Substitute.For<IPlatformCommissionRepository>();
    private readonly IConnectCommissionRateResolver _rateResolver =
        Substitute.For<IConnectCommissionRateResolver>();
    private readonly ICustomerAccountSubscriptionRepository _userSubRepo =
        Substitute.For<ICustomerAccountSubscriptionRepository>();
    private readonly IStripeEventLogRepository _stripeEventLogRepo =
        Substitute.For<IStripeEventLogRepository>();
    private readonly IStripeConnectService _connectService =
        Substitute.For<IStripeConnectService>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<ProcessConnectWebhookCommandHandler> _logger = Substitute.For<
        ILogger<ProcessConnectWebhookCommandHandler>
    >();

    private readonly ProcessConnectWebhookCommandHandler _sut;

    public ProcessConnectWebhookCommandHandlerPaymentIntentTests()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        _sut = new ProcessConnectWebhookCommandHandler(
            _accountRepo,
            _commissionRepo,
            _rateResolver,
            _userSubRepo,
            _stripeEventLogRepo,
            _connectService,
            _enc,
            _unitOfWork,
            _publisher,
            _localizer,
            _logger
        );
    }

    [Fact]
    public async Task HandlePaymentIntentSucceeded_NoSubscriptionMetadata_RecordsCommissionWithNullCustomerAccountSubscriptionId()
    {
        // A Connect payment with no scr_user_sub_id metadata (e.g. a facility booking or academy
        // payment, not a platform subscription purchase) must still record a commission — with
        // CustomerAccountSubscriptionId left null, never a fabricated Guid.Empty that violates the FK.
        var accountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var account = new TenantStripeAccount
        {
            Id = accountId,
            TenantId = tenantId,
            StripeAccountId = ConnectedAccountId,
        };

        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(
                CreatePaymentIntentWebhookEvent(
                    new ConnectPaymentIntentEvent(
                        ConnectedAccountId,
                        "pi_no_sub",
                        10000m,
                        1000m,
                        "usd",
                        new Dictionary<string, string>()
                    )
                )
            );
        _commissionRepo
            .GetByPaymentIntentIdAsync("pi_no_sub", Arg.Any<CancellationToken>())
            .Returns((PlatformCommission?)null);
        _accountRepo
            .GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _rateResolver.ResolveAsync(account, tenantId, Arg.Any<CancellationToken>()).Returns(0.12m);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _commissionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PlatformCommission>(c =>
                    c.CustomerAccountSubscriptionId == null
                    && c.CommissionRate == 0.12m
                    && c.TenantId == tenantId
                    && c.StripePaymentIntentId == "pi_no_sub"
                ),
                Arg.Any<CancellationToken>()
            );
        await _userSubRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandlePaymentIntentSucceeded_ValidSubscriptionMetadata_ActivatesSubscriptionAndLinksCommission()
    {
        var accountId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var account = new TenantStripeAccount
        {
            Id = accountId,
            TenantId = tenantId,
            StripeAccountId = ConnectedAccountId,
        };
        var userSub = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = Guid.NewGuid(),
            TenantId = tenantId,
            TenantPlanId = Guid.NewGuid(),
            Status = CustomerAccountSubscriptionStatus.PendingPayment,
        };

        var metadata = new Dictionary<string, string>
        {
            ["scr_user_sub_id"] = userSub.Id.ToString(), // dev/test fallback: raw (unencrypted) Guid
            ["scripeBillingCycle"] = "Monthly",
        };

        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(
                CreatePaymentIntentWebhookEvent(
                    new ConnectPaymentIntentEvent(
                        ConnectedAccountId,
                        "pi_with_sub",
                        5000m,
                        500m,
                        "usd",
                        metadata
                    )
                )
            );
        _commissionRepo
            .GetByPaymentIntentIdAsync("pi_with_sub", Arg.Any<CancellationToken>())
            .Returns((PlatformCommission?)null);
        _accountRepo
            .GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _rateResolver.ResolveAsync(account, tenantId, Arg.Any<CancellationToken>()).Returns(0.10m);
        _enc.TryDecrypt(userSub.Id.ToString()).Returns((Guid?)null); // not AES-encrypted → falls back to raw parse
        _userSubRepo.GetByIdAsync(userSub.Id, Arg.Any<CancellationToken>()).Returns(userSub);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        userSub.Status.Should().Be(CustomerAccountSubscriptionStatus.Active);
        userSub.ExternalPaymentId.Should().Be("pi_with_sub");
        await _commissionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PlatformCommission>(c =>
                    c.CustomerAccountSubscriptionId == userSub.Id && c.CommissionRate == 0.10m
                ),
                Arg.Any<CancellationToken>()
            );
        await _publisher
            .Received(1)
            .Publish(
                Arg.Any<DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task HandlePaymentIntentSucceeded_RejectsSubscriptionFromDifferentTenant()
    {
        var accountId = Guid.NewGuid();
        var accountTenantId = Guid.NewGuid();
        var account = new TenantStripeAccount
        {
            Id = accountId,
            TenantId = accountTenantId,
            StripeAccountId = ConnectedAccountId,
        };
        var userSub = new CustomerAccountSubscription
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            TenantPlanId = Guid.NewGuid(),
            Status = CustomerAccountSubscriptionStatus.PendingPayment,
        };
        var metadata = new Dictionary<string, string>
        {
            ["scr_user_sub_id"] = userSub.Id.ToString(),
            ["scripeBillingCycle"] = "Monthly",
        };

        _connectService
            .VerifyAndParseWebhook(Arg.Any<string>(), Arg.Any<string>())
            .Returns(
                CreatePaymentIntentWebhookEvent(
                    new ConnectPaymentIntentEvent(
                        ConnectedAccountId,
                        "pi_cross_tenant_sub",
                        5000m,
                        500m,
                        "usd",
                        metadata
                    )
                )
            );
        _commissionRepo
            .GetByPaymentIntentIdAsync("pi_cross_tenant_sub", Arg.Any<CancellationToken>())
            .Returns((PlatformCommission?)null);
        _accountRepo
            .GetByStripeAccountIdAsync(ConnectedAccountId, Arg.Any<CancellationToken>())
            .Returns(account);
        _accountRepo.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _rateResolver
            .ResolveAsync(account, accountTenantId, Arg.Any<CancellationToken>())
            .Returns(0.10m);
        _enc.TryDecrypt(userSub.Id.ToString()).Returns((Guid?)null);
        _userSubRepo.GetByIdAsync(userSub.Id, Arg.Any<CancellationToken>()).Returns(userSub);

        var result = await _sut.Handle(
            new ProcessConnectWebhookCommand("{}", "sig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        userSub.Status.Should().Be(CustomerAccountSubscriptionStatus.PendingPayment);
        await _commissionRepo
            .Received(1)
            .AddAsync(
                Arg.Is<PlatformCommission>(commission =>
                    commission.TenantId == accountTenantId && commission.CustomerAccountSubscriptionId == null
                ),
                Arg.Any<CancellationToken>()
            );
        await _publisher
            .DidNotReceive()
            .Publish(
                Arg.Any<DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static ConnectWebhookEvent CreatePaymentIntentWebhookEvent(
        ConnectPaymentIntentEvent piEvent
    ) =>
        new(
            EventId: "evt_payment_intent_test_1",
            EventType: "payment_intent.succeeded",
            AccountId: ConnectedAccountId,
            AccountUpdate: null,
            PayoutEvent: null,
            PaymentIntentEvent: piEvent
        );
}
