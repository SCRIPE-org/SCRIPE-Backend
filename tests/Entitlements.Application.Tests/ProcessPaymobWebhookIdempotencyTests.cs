using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class ProcessPaymobWebhookIdempotencyTests
{
    private const string EventKey = "paymob:txn_123:paymob.transaction.success";

    [Fact]
    public async Task Handle_CompletedDuplicate_ReturnsSuccessWithoutSideEffects()
    {
        var existing = CreateEventLog("Completed");
        var context = CreateContext(existing);

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await context
            .EventLogs.DidNotReceive()
            .AddAsync(Arg.Any<PaymobEventLog>(), Arg.Any<CancellationToken>());
        await context
            .Orchestrator.DidNotReceive()
            .IsTransactionAlreadyProcessedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await context
            .Recovery.DidNotReceive()
            .RecoverPaidSessionAsync(
                Arg.Any<PendingSignupSession>(),
                Arg.Any<GatewayCheckoutSessionInfo>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ConcurrentUniqueInsertLoss_ReturnsRetryableAlreadyProcessing()
    {
        var concurrent = CreateEventLog("Processing");
        var context = CreateContext(null);
        context
            .EventLogs.GetByEventIdAsync(EventKey, Arg.Any<CancellationToken>())
            .Returns((PaymobEventLog?)null, concurrent);
        context
            .UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("unique constraint"));

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
        await context
            .Orchestrator.DidNotReceive()
            .IsTransactionAlreadyProcessedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StaleProcessing_RetriesAndIncrementsAttempt()
    {
        var stale = CreateEventLog("Processing");
        stale.ProcessedAt = DateTime.UtcNow.AddMinutes(-6);
        stale.AttemptCount = 1;
        var context = CreateContext(stale);
        context
            .EventLogs.TryClaimForRetryAsync(
                EventKey,
                Arg.Any<DateTime>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        context
            .Orchestrator.RecordTenantRecurringPaymentAsync(
                Arg.Any<string>(),
                PaymentGatewayType.Paymob,
                "txn_123",
                1500m,
                Currency.EGP,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        stale.AttemptCount.Should().Be(2);
        stale.Status.Should().Be("Completed");
        stale.ErrorMessage.Should().BeNull();
        await context.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StaleProcessingClaimLost_ReturnsRetryableResultWithoutPaymentEffects()
    {
        var stale = CreateEventLog("Processing");
        stale.ProcessedAt = DateTime.UtcNow.AddMinutes(-6);
        var context = CreateContext(stale);
        context
            .EventLogs.TryClaimForRetryAsync(
                EventKey,
                Arg.Any<DateTime>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
        await context
            .Orchestrator.DidNotReceive()
            .IsTransactionAlreadyProcessedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantRecurringPaymentAsync(
                Arg.Any<string>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<CancellationToken>()
            );
        await context.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RefundAfterSuccess_IsNotSkippedByTransactionIdGuard()
    {
        var verification = CreateVerification("paymob.transaction.refunded");
        var context = CreateContext(null, verification);
        context
            .Transactions.GetByGatewayTransactionIdAsync("txn_123", Arg.Any<CancellationToken>())
            .Returns(
                new PaymentTransaction
                {
                    Id = Guid.NewGuid(),
                    TenantId = Guid.NewGuid(),
                    Gateway = PaymentGatewayType.Paymob,
                    GatewayTransactionId = "txn_123",
                    Currency = Currency.EGP,
                    Amount = 1500m,
                    Status = TransactionStatus.Succeeded,
                }
            );
        context
            .Orchestrator.RecordTenantRefundAsync(
                "txn_123",
                1500m,
                PaymentGatewayType.Paymob,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await context
            .Orchestrator.Received(1)
            .RecordTenantRefundAsync(
                "txn_123",
                1500m,
                PaymentGatewayType.Paymob,
                Arg.Any<CancellationToken>()
            );
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantPaymentFailureAsync(
                Arg.Any<string>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_FailedPayment_RecordsFailureInsteadOfRefund()
    {
        var verification = CreateVerification("paymob.transaction.failed");
        var context = CreateContext(null, verification);
        context
            .Orchestrator.RecordTenantPaymentFailureAsync(
                Arg.Any<string>(),
                PaymentGatewayType.Paymob,
                "txn_123",
                1500m,
                Currency.EGP,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await context
            .Orchestrator.Received(1)
            .RecordTenantPaymentFailureAsync(
                verification.Metadata["merchant_order_id"],
                PaymentGatewayType.Paymob,
                "txn_123",
                1500m,
                Currency.EGP,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantRefundAsync(
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_OutOfOrderFailure_DoesNotDowngradeCompletedDirectSignup()
    {
        var pending = new PendingSignupSession
        {
            Id = Guid.NewGuid(),
            SessionId = "987654321",
            PaymentGateway = PaymentGatewayType.Paymob.ToString(),
            EditionId = "enc_edition",
            BillingCycle = BillingCycle.Monthly.ToString(),
            Currency = Currency.EGP.ToString(),
            ContactEmail = "customer@example.com",
            Status = "Completed",
            TenantId = "enc_tenant",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };
        var verification = CreateVerification(
            "paymob.transaction.failed",
            pending.Id.ToString(),
            pending.SessionId
        );
        var context = CreateContext(null, verification, pending);

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        pending.Status.Should().Be("Completed");
        context.PendingSessions.DidNotReceive().Update(Arg.Any<PendingSignupSession>());
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantPaymentFailureAsync(
                Arg.Any<string>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NamespacedTenantMetadataCannotRouteToAnotherTenantsSubscription()
    {
        var expectedTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        var verification = CreateVerification(
            "paymob.transaction.success",
            subscriptionId.ToString()
        );
        var context = CreateContext(null, verification);
        context
            .Subscriptions.GetByIdAsync(subscriptionId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantSubscription
                {
                    Id = subscriptionId,
                    TenantId = otherTenantId,
                    Status = SubscriptionStatus.PendingPayment,
                }
            );
        var payload = $$"""
            {
              "obj": {
                "payment_key_claims": {
                  "extra": {
                    "scr_tenant_id": "{{expectedTenantId}}"
                  }
                }
              }
            }
            """;

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand(payload, "valid-hmac"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.InvalidTenantContext");
        await context
            .Orchestrator.DidNotReceive()
            .ActivateTenantSubscriptionAsync(
                Arg.Any<Guid>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantRecurringPaymentAsync(
                Arg.Any<string>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_InvalidCurrency_FailsWithoutPaymentSideEffects()
    {
        var verification = CreateVerification("paymob.transaction.success");
        verification.Metadata["currency"] = "NOT_A_CURRENCY";
        var context = CreateContext(null, verification);

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.InvalidPaymentData");
        context.AddedEvents.Should().ContainSingle();
        context.AddedEvents[0].Status.Should().Be("Failed");
        await context
            .Orchestrator.DidNotReceive()
            .RecordTenantRecurringPaymentAsync(
                Arg.Any<string>(),
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<decimal>(),
                Arg.Any<Currency>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static TestContext CreateContext(
        PaymobEventLog? existing,
        WebhookVerificationResult? verificationOverride = null,
        PendingSignupSession? pendingSession = null
    )
    {
        var verification = verificationOverride ?? CreateVerification("paymob.transaction.success");
        var eventKey = $"paymob:{verification.EventId}:{verification.EventType.ToLowerInvariant()}";

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), "valid-hmac", Arg.Any<CancellationToken>())
            .Returns(verification);

        var services = new ServiceCollection()
            .AddKeyedSingleton("Paymob", gateway)
            .BuildServiceProvider();

        var eventLogs = Substitute.For<IPaymobEventLogRepository>();
        eventLogs.GetByEventIdAsync(eventKey, Arg.Any<CancellationToken>()).Returns(existing);
        var addedEvents = new List<PaymobEventLog>();
        eventLogs
            .AddAsync(Arg.Any<PaymobEventLog>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var added = call.Arg<PaymobEventLog>();
                addedEvents.Add(added);
                return added;
            });

        var pendingSessions = Substitute.For<IPendingSignupSessionRepository>();
        pendingSessions
            .GetBySessionIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                pendingSession is not null && call.ArgAt<string>(0) == pendingSession.SessionId
                    ? pendingSession
                    : null
            );

        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var orchestrator = Substitute.For<IWebhookOrchestrator>();
        var recovery = Substitute.For<IDirectSignupCheckoutRecoveryService>();
        var subscriptions = Substitute.For<ISubscriptionRepository>();
        var transactions = Substitute.For<IPaymentTransactionRepository>();

        var handler = new ProcessPaymobWebhookCommandHandler(
            services,
            orchestrator,
            subscriptions,
            transactions,
            pendingSessions,
            eventLogs,
            recovery,
            unitOfWork,
            Substitute.For<ITenantPaymentGatewayContext>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILogger<ProcessPaymobWebhookCommandHandler>>()
        );

        return new TestContext(
            handler,
            eventLogs,
            pendingSessions,
            subscriptions,
            transactions,
            unitOfWork,
            orchestrator,
            recovery,
            addedEvents
        );
    }

    private static WebhookVerificationResult CreateVerification(
        string eventType,
        string? merchantOrderId = null,
        string paymobOrderId = "987654321"
    ) =>
        new()
        {
            IsValid = true,
            EventType = eventType,
            EventId = "txn_123",
            Metadata = new Dictionary<string, string>
            {
                ["paymob_transaction_id"] = "txn_123",
                ["paymob_order_id"] = paymobOrderId,
                ["merchant_order_id"] = merchantOrderId ?? Guid.NewGuid().ToString(),
                ["amount_cents"] = "150000",
                ["currency"] = "EGP",
                ["paymob_card_token"] = "sensitive_card_token",
            },
        };

    private static PaymobEventLog CreateEventLog(string status) =>
        new()
        {
            Id = Guid.NewGuid(),
            PaymobEventId = EventKey,
            EventType = "paymob.transaction.success",
            Status = status,
            AttemptCount = 1,
            SafeMetadataJson = "{}",
            ProcessedAt = DateTime.UtcNow,
            IsActive = true,
        };

    private sealed record TestContext(
        ProcessPaymobWebhookCommandHandler Handler,
        IPaymobEventLogRepository EventLogs,
        IPendingSignupSessionRepository PendingSessions,
        ISubscriptionRepository Subscriptions,
        IPaymentTransactionRepository Transactions,
        IEntitlementsUnitOfWork UnitOfWork,
        IWebhookOrchestrator Orchestrator,
        IDirectSignupCheckoutRecoveryService Recovery,
        List<PaymobEventLog> AddedEvents
    );
}
