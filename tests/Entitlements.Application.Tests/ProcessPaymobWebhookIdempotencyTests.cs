using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using FluentAssertions;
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
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await context.EventLogs.DidNotReceive().AddAsync(
            Arg.Any<PaymobEventLog>(),
            Arg.Any<CancellationToken>());
        await context.Orchestrator.DidNotReceive().IsTransactionAlreadyProcessedAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        await context.Recovery.DidNotReceive().RecoverPaidSessionAsync(
            Arg.Any<PendingSignupSession>(),
            Arg.Any<GatewayCheckoutSessionInfo>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConcurrentUniqueInsertLoss_ReturnsRetryableAlreadyProcessing()
    {
        var concurrent = CreateEventLog("Processing");
        var context = CreateContext(null);
        context.EventLogs.GetByEventIdAsync(EventKey, Arg.Any<CancellationToken>())
            .Returns((PaymobEventLog?)null, concurrent);
        context.UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("unique constraint"));

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
        await context.Orchestrator.DidNotReceive().IsTransactionAlreadyProcessedAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_StaleProcessing_RetriesAndIncrementsAttempt()
    {
        var stale = CreateEventLog("Processing");
        stale.ProcessedAt = DateTime.UtcNow.AddMinutes(-6);
        stale.AttemptCount = 1;
        var context = CreateContext(stale);
        context.Orchestrator.IsTransactionAlreadyProcessedAsync(
                "txn_123",
                Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await context.Handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        stale.AttemptCount.Should().Be(2);
        stale.Status.Should().Be("Completed");
        stale.ErrorMessage.Should().BeNull();
        await context.UnitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static TestContext CreateContext(PaymobEventLog? existing)
    {
        var verification = new WebhookVerificationResult
        {
            IsValid = true,
            EventType = "paymob.transaction.success",
            EventId = "txn_123",
            Metadata = new Dictionary<string, string>
            {
                ["paymob_transaction_id"] = "txn_123",
                ["paymob_order_id"] = "987654321",
                ["merchant_order_id"] = Guid.NewGuid().ToString(),
                ["amount_cents"] = "150000",
                ["currency"] = "EGP",
                ["paymob_card_token"] = "sensitive_card_token",
            },
        };

        var gateway = Substitute.For<IPaymentGateway>();
        gateway.VerifyWebhookAsync("{}", "valid-hmac", Arg.Any<CancellationToken>())
            .Returns(verification);

        var services = new ServiceCollection()
            .AddKeyedSingleton("Paymob", gateway)
            .BuildServiceProvider();

        var eventLogs = Substitute.For<IPaymobEventLogRepository>();
        eventLogs.GetByEventIdAsync(EventKey, Arg.Any<CancellationToken>())
            .Returns(existing);
        eventLogs.AddAsync(Arg.Any<PaymobEventLog>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<PaymobEventLog>());

        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var orchestrator = Substitute.For<IWebhookOrchestrator>();
        var recovery = Substitute.For<IDirectSignupCheckoutRecoveryService>();

        var handler = new ProcessPaymobWebhookCommandHandler(
            services,
            orchestrator,
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IPendingSignupSessionRepository>(),
            eventLogs,
            recovery,
            unitOfWork,
            Substitute.For<ITenantPaymentGatewayContext>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILogger<ProcessPaymobWebhookCommandHandler>>());

        return new TestContext(handler, eventLogs, unitOfWork, orchestrator, recovery);
    }

    private static PaymobEventLog CreateEventLog(string status) => new()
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
        IEntitlementsUnitOfWork UnitOfWork,
        IWebhookOrchestrator Orchestrator,
        IDirectSignupCheckoutRecoveryService Recovery);
}
