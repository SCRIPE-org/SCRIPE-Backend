using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class BillingWebhookSecurityTests
{
    [Fact]
    public async Task PaymobWebhook_PayloadSupplyingTenantId_NeverLoadsTenantGatewayOrSetsOverride()
    {
        var attackerTenantId = Guid.NewGuid();
        var pendingSessionId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(
            new
            {
                obj = new
                {
                    order = new { id = 111222, merchant_order_id = pendingSessionId },
                    payment_key_claims = new { extra = new { tenant_id = attackerTenantId } },
                },
            }
        );

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(payload, "attacker-hmac", Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

        var tenantGatewayRepo = Substitute.For<ITenantPaymentGatewayRepository>();
        var tenantContext = Substitute.For<ITenantPaymentGatewayContext>();
        var services = new ServiceCollection()
            .AddKeyedSingleton("Paymob", gateway)
            .AddSingleton(tenantGatewayRepo)
            .BuildServiceProvider();

        var handler = new ProcessPaymobWebhookCommandHandler(
            services,
            Substitute.For<IWebhookOrchestrator>(),
            Substitute.For<ISubscriptionRepository>(),
            Substitute.For<IPaymentTransactionRepository>(),
            Substitute.For<IPendingSignupSessionRepository>(),
            Substitute.For<IPaymobEventLogRepository>(),
            Substitute.For<IDirectSignupCheckoutRecoveryService>(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            tenantContext,
            Substitute.For<IIdEncryptionService>(),
            NullLogger<ProcessPaymobWebhookCommandHandler>.Instance
        );

        var result = await handler.Handle(
            new ProcessPaymobWebhookCommand(payload, "attacker-hmac"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.InvalidSignature");
        await tenantGatewayRepo
            .DidNotReceive()
            .GetByTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        tenantContext
            .DidNotReceive()
            .SetOverride(
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>()
            );
        tenantContext.Received(2).Clear();
    }

    [Fact]
    public async Task PayPalWebhook_PayloadSupplyingTenantCustomId_NeverLoadsTenantGatewayOrSetsOverride()
    {
        var attackerTenantId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(
            new
            {
                id = "WH-ATTACK-1",
                event_type = "BILLING.SUBSCRIPTION.CANCELLED",
                resource = new
                {
                    custom_id = $"scripe:{attackerTenantId}",
                    billing_agreement_id = "I-VICTIM-SUB",
                },
            }
        );

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(payload, "{}", Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

        var tenantGatewayRepo = Substitute.For<ITenantPaymentGatewayRepository>();
        var tenantContext = Substitute.For<ITenantPaymentGatewayContext>();
        var services = new ServiceCollection()
            .AddKeyedSingleton("PayPal", gateway)
            .AddSingleton(tenantGatewayRepo)
            .BuildServiceProvider();

        var handler = CreatePayPalHandler(
            services,
            Substitute.For<IWebhookOrchestrator>(),
            tenantContext
        );
        var result = await handler.Handle(
            new ProcessPayPalWebhookCommand(payload, "{}"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await tenantGatewayRepo
            .DidNotReceive()
            .GetByTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        tenantContext
            .DidNotReceive()
            .SetOverride(
                Arg.Any<PaymentGatewayType>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>()
            );
        tenantContext.Received(2).Clear();
    }

    [Fact]
    public async Task PayPalWebhook_DuplicateCancelEvent_ExecutesOrchestratorOnlyOnce()
    {
        var receipts = new Dictionary<string, PipelineIdempotencyReceipt>(StringComparer.Ordinal);
        var receiptStore = Substitute.For<IDurableIdempotencyReceiptStore>();
        receiptStore
            .GetReceiptAsync(
                "platform",
                "PayPalWebhook",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => receipts.TryGetValue(call.ArgAt<string>(2), out var r) ? r : null);
        receiptStore
            .SaveReceiptAsync(
                "platform",
                Arg.Any<PipelineIdempotencyReceipt>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var r = call.ArgAt<PipelineIdempotencyReceipt>(1);
                receipts[r.KeyHash] = r;
                return Task.CompletedTask;
            });

        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var verification = new WebhookVerificationResult
        {
            IsValid = true,
            EventId = "WH-CANCEL-100",
            EventType = "BILLING.SUBSCRIPTION.CANCELLED",
            Metadata = new Dictionary<string, string> { ["paypal_subscription_id"] = "I-SUB-1" },
        };
        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(verification, verification);

        var orchestrator = Substitute.For<IWebhookOrchestrator>();
        orchestrator
            .IsTransactionAlreadyProcessedAsync("WH-CANCEL-100", Arg.Any<CancellationToken>())
            .Returns(false);
        orchestrator
            .CancelTenantSubscriptionAsync("I-SUB-1", Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var services = new ServiceCollection()
            .AddKeyedSingleton("PayPal", gateway)
            .AddSingleton(receiptStore)
            .AddSingleton(cache)
            .BuildServiceProvider();

        var handler = CreatePayPalHandler(services, orchestrator);
        var first = await handler.Handle(
            new ProcessPayPalWebhookCommand("{}", "{}"),
            CancellationToken.None
        );
        var second = await handler.Handle(
            new ProcessPayPalWebhookCommand("{}", "{}"),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        await orchestrator
            .Received(1)
            .CancelTenantSubscriptionAsync("I-SUB-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PayPalWebhook_ConcurrentInFlightLockHeld_ReturnsAlreadyProcessingFailure()
    {
        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new WebhookVerificationResult
                {
                    IsValid = true,
                    EventId = "WH-SUSPEND-99",
                    EventType = "BILLING.SUBSCRIPTION.SUSPENDED",
                    Metadata = new Dictionary<string, string>
                    {
                        ["paypal_subscription_id"] = "I-SUB-99",
                    },
                }
            );

        var orchestrator = Substitute.For<IWebhookOrchestrator>();
        var services = new ServiceCollection()
            .AddKeyedSingleton("PayPal", gateway)
            .AddSingleton(cache)
            .BuildServiceProvider();
        var handler = CreatePayPalHandler(services, orchestrator);

        var result = await handler.Handle(
            new ProcessPayPalWebhookCommand("{}", "{}"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.EventAlreadyProcessing");
        await orchestrator
            .DidNotReceive()
            .SuspendTenantSubscriptionAsync(
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PayPalWebhook_MissingEventId_ReturnsInvalidEventValidationFailure()
    {
        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                new WebhookVerificationResult
                {
                    IsValid = true,
                    EventId = string.Empty,
                    EventType = "BILLING.SUBSCRIPTION.CANCELLED",
                }
            );

        var services = new ServiceCollection()
            .AddKeyedSingleton("PayPal", gateway)
            .BuildServiceProvider();
        var handler = CreatePayPalHandler(services, Substitute.For<IWebhookOrchestrator>());

        var result = await handler.Handle(
            new ProcessPayPalWebhookCommand("{}", "{}"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Webhook.InvalidEvent");
    }

    [Fact]
    public async Task PaymobPaymentGateway_VerifyWebhookAsync_RejectsSingleNibbleTamper()
    {
        const string hmacSecret = "super_secret_platform_hmac_key";
        var settings = Options.Create(
            new PaymobSettings
            {
                Enabled = true,
                ApiKey = "k",
                HmacSecret = hmacSecret,
                IntegrationId = "1",
                IframeId = "2",
            }
        );
        var client = new PaymobHttpClient(
            new HttpClient(),
            settings,
            Substitute.For<ITenantPaymentGatewayContext>(),
            NullLogger<PaymobHttpClient>.Instance
        );
        var gateway = new PaymobPaymentGateway(
            client,
            settings,
            NullLogger<PaymobPaymentGateway>.Instance
        );

        var payload = """
            {"type":"TRANSACTION","obj":{"amount_cents":1000,"created_at":"2026-01-01","currency":"EGP","error_occured":false,"has_parent_transaction":false,"id":42,"integration_id":1,"is_3d_secure":true,"is_auth":false,"is_capture":false,"is_refunded":false,"is_standalone_payment":true,"is_voided":false,"order":{"id":99,"merchant_order_id":"sub-1"},"owner":5,"pending":false,"source_data":{"pan":"1234","sub_type":"MasterCard","type":"card"},"success":true}}
            """;

        var obj = JsonDocument.Parse(payload).RootElement.GetProperty("obj");
        var concat =
            $"{obj.GetProperty("amount_cents").GetInt64()}2026-01-01EGPfalsefalse421truefalsefalsefalsetruefalse995false1234MasterCardcardtrue";
        var validHexUpper = Convert.ToHexString(
            HMACSHA512.HashData(Encoding.UTF8.GetBytes(hmacSecret), Encoding.UTF8.GetBytes(concat))
        );
        var tamperedHex = (validHexUpper[0] == 'A' ? 'B' : 'A') + validHexUpper[1..];

        (await gateway.VerifyWebhookAsync(payload, validHexUpper)).IsValid.Should().BeTrue();
        (await gateway.VerifyWebhookAsync(payload, tamperedHex)).IsValid.Should().BeFalse();
        (await gateway.VerifyWebhookAsync(payload, "zz" + validHexUpper[2..]))
            .IsValid.Should()
            .BeFalse();
    }

    private static ProcessPayPalWebhookCommandHandler CreatePayPalHandler(
        IServiceProvider services,
        IWebhookOrchestrator orchestrator,
        ITenantPaymentGatewayContext? tenantContext = null
    ) =>
        new(
            services,
            orchestrator,
            tenantContext ?? Substitute.For<ITenantPaymentGatewayContext>(),
            Substitute.For<IIdEncryptionService>(),
            NullLogger<ProcessPayPalWebhookCommandHandler>.Instance
        );
}
