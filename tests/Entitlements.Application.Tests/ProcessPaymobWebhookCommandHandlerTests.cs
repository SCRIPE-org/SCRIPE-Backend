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

public sealed class ProcessPaymobWebhookCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenPaymobOrderMatchesDirectSignupSession_RoutesToRecovery()
    {
        var pendingSession = new PendingSignupSession
        {
            Id = Guid.NewGuid(),
            SessionId = "987654321",
            PaymentGateway = PaymentGatewayType.Paymob.ToString(),
            EditionId = "enc_edition",
            BillingCycle = BillingCycle.Monthly.ToString(),
            Currency = Currency.EGP.ToString(),
            ContactEmail = "customer@example.com",
            Status = "CheckoutCreated",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsActive = true,
        };

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync("{}", "valid-hmac", Arg.Any<CancellationToken>())
            .Returns(
                new WebhookVerificationResult
                {
                    IsValid = true,
                    EventType = "paymob.transaction.success",
                    EventId = "txn_123",
                    Metadata = new Dictionary<string, string>
                    {
                        ["paymob_transaction_id"] = "txn_123",
                        ["paymob_order_id"] = pendingSession.SessionId,
                        ["merchant_order_id"] = pendingSession.Id.ToString(),
                        ["amount_cents"] = "150000",
                        ["currency"] = "EGP",
                        ["paymob_card_token"] = "card_token_123",
                    },
                }
            );

        var services = new ServiceCollection()
            .AddKeyedSingleton("Paymob", gateway)
            .BuildServiceProvider();

        var orchestrator = Substitute.For<IWebhookOrchestrator>();
        orchestrator
            .IsTransactionAlreadyProcessedAsync("txn_123", Arg.Any<CancellationToken>())
            .Returns(false);

        var pendingSessions = Substitute.For<IPendingSignupSessionRepository>();
        pendingSessions
            .GetBySessionIdAsync(pendingSession.SessionId, Arg.Any<CancellationToken>())
            .Returns(pendingSession);

        var recovery = Substitute.For<IDirectSignupCheckoutRecoveryService>();
        recovery
            .RecoverPaidSessionAsync(
                pendingSession,
                Arg.Any<GatewayCheckoutSessionInfo>(),
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        PaymobEventLog? capturedEventLog = null;
        var paymobEvents = Substitute.For<IPaymobEventLogRepository>();
        paymobEvents
            .GetByEventIdAsync(
                "paymob:txn_123:paymob.transaction.success",
                Arg.Any<CancellationToken>()
            )
            .Returns((PaymobEventLog?)null);
        paymobEvents
            .AddAsync(Arg.Any<PaymobEventLog>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedEventLog = call.Arg<PaymobEventLog>();
                return capturedEventLog;
            });

        var unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var handler = new ProcessPaymobWebhookCommandHandler(
            services,
            orchestrator,
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IPaymentTransactionRepository>(),
            pendingSessions,
            paymobEvents,
            recovery,
            unitOfWork,
            Substitute.For<ITenantPaymentGatewayContext>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILogger<ProcessPaymobWebhookCommandHandler>>()
        );

        var result = await handler.Handle(
            new ProcessPaymobWebhookCommand("{}", "valid-hmac"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedEventLog.Should().NotBeNull();
        capturedEventLog!.Status.Should().Be("Completed");
        capturedEventLog.AttemptCount.Should().Be(1);
        capturedEventLog.SafeMetadataJson.Should().NotContain("card_token_123");
        await recovery
            .Received(1)
            .RecoverPaidSessionAsync(
                pendingSession,
                Arg.Is<GatewayCheckoutSessionInfo>(session =>
                    session.SessionId == pendingSession.SessionId
                    && session.Status == "complete"
                    && session.PaymentStatus == "paid"
                    && session.GatewayPaymentIntentId == "txn_123"
                    && session.GatewayCustomerId == "card_token_123"
                    && session.AmountTotal == 1500m
                    && session.Currency == "EGP"
                    && session.Metadata["payment_gateway"] == "Paymob"
                    && session.Metadata["pendingSessionId"] == pendingSession.Id.ToString()
                ),
                false,
                Arg.Any<CancellationToken>()
            );
        await orchestrator
            .DidNotReceive()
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
    }
}
