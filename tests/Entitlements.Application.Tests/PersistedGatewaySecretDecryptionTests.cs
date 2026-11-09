using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Domain.Enums;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.ProcessPaymobWebhook;
using Entitlements.Application.Commands.Billing.ProcessPayPalWebhook;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Recovery Batch 3 / F-16: three sites decode PERSISTED tenant payment-gateway
/// secrets (PayPal/Paymob API key, secret key, webhook secret) with the throwing
/// DecryptString, no surrounding try/catch. A stale key rotation or a corrupted
/// row previously crashed webhook processing / gateway resolution with an
/// uncontrolled 500 instead of falling back to platform defaults.
///
/// Uses a REAL IdEncryptionService with a rotated key to produce ciphertext that
/// genuinely fails to decrypt under the "current" key -- the same technique used
/// for MediaMalformedIdTests' stale-key-rotation case.
/// </summary>
public sealed class PersistedGatewaySecretDecryptionTests
{
    private readonly IIdEncryptionService _currentKeyEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    private readonly IIdEncryptionService _rotatedKeyEncryption = new IdEncryptionService(
        Options.Create(
            new IdEncryptionOptions { Key = "a-completely-different-recovery-test-key-0002" }
        )
    );

    private string StaleSecret() => _rotatedKeyEncryption.Encrypt(Guid.NewGuid());

    [Fact]
    public async Task ProcessPayPalWebhook_CorruptedTenantSecret_DoesNotThrow_FallsBackToPlatformDefaults()
    {
        var tenantId = Guid.NewGuid();
        var payload = $"{{\"resource\":{{\"custom_id\":\"scripe:{tenantId}\"}}}}";

        var tenantGateway = new TenantPaymentGateway
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Gateway = PaymentGatewayType.PayPal,
            IsEnabled = true,
            EncryptedApiKey = StaleSecret(),
            EncryptedSecretKey = StaleSecret(),
            EncryptedWebhookSecret = StaleSecret(),
        };

        var tenantGatewayRepo = Substitute.For<ITenantPaymentGatewayRepository>();
        tenantGatewayRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantPaymentGateway> { tenantGateway });

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

        var services = new ServiceCollection()
            .AddKeyedSingleton("PayPal", gateway)
            .AddSingleton(tenantGatewayRepo)
            .BuildServiceProvider();

        var handler = new ProcessPayPalWebhookCommandHandler(
            services,
            Substitute.For<IWebhookOrchestrator>(),
            Substitute.For<ITenantPaymentGatewayContext>(),
            _currentKeyEncryption,
            Substitute.For<ILogger<ProcessPayPalWebhookCommandHandler>>()
        );

        var command = new ProcessPayPalWebhookCommand(payload, "sig");

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a stale/corrupted tenant gateway secret must not crash webhook processing"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse("the invalid signature must still be rejected cleanly");
    }

    [Fact]
    public async Task ProcessPaymobWebhook_CorruptedTenantSecret_DoesNotThrow_FallsBackToPlatformDefaults()
    {
        var tenantId = Guid.NewGuid();
        var payload =
            $"{{\"obj\":{{\"order\":{{\"merchant_order_id\":\"scripe_T_{tenantId}\"}}}}}}";

        var tenantGateway = new TenantPaymentGateway
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Paymob,
            IsEnabled = true,
            EncryptedApiKey = StaleSecret(),
            EncryptedSecretKey = StaleSecret(),
            EncryptedWebhookSecret = StaleSecret(),
        };

        var tenantGatewayRepo = Substitute.For<ITenantPaymentGatewayRepository>();
        tenantGatewayRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantPaymentGateway> { tenantGateway });

        var gateway = Substitute.For<IPaymentGateway>();
        gateway
            .VerifyWebhookAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new WebhookVerificationResult { IsValid = false });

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
            Substitute.For<ITenantPaymentGatewayContext>(),
            _currentKeyEncryption,
            Substitute.For<ILogger<ProcessPaymobWebhookCommandHandler>>()
        );

        var command = new ProcessPaymobWebhookCommand(payload, "sig");

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a stale/corrupted tenant gateway secret must not crash webhook processing"
            );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse("the invalid signature must still be rejected cleanly");
    }

    [Fact]
    public async Task PaymentGatewayResolver_CorruptedTenantSecret_DoesNotThrow_FallsBackToDefaultGateway()
    {
        var tenantId = Guid.NewGuid();

        var tenantGateway = new TenantPaymentGateway
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Gateway = PaymentGatewayType.Paymob,
            IsEnabled = true,
            EncryptedApiKey = StaleSecret(),
            EncryptedSecretKey = StaleSecret(),
            EncryptedWebhookSecret = StaleSecret(),
        };

        var tenantGatewayRepo = Substitute.For<ITenantPaymentGatewayRepository>();
        tenantGatewayRepo
            .GetByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<TenantPaymentGateway> { tenantGateway });

        var subscriptionRepo = Substitute.For<ISubscriptionRepository>();
        subscriptionRepo
            .GetActiveForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Entitlements.Domain.Entities.TenantSubscription>());

        var paymobGateway = Substitute.For<IPaymentGateway>();
        var services = new ServiceCollection()
            .AddKeyedSingleton("Paymob", paymobGateway)
            .AddSingleton(tenantGatewayRepo)
            .AddSingleton(subscriptionRepo)
            .BuildServiceProvider();

        var resolver = new PaymentGatewayResolver(
            services,
            Options.Create(
                new PaymentGatewaySettings { DefaultGateway = "Paymob", PaymobEnabled = true }
            ),
            Options.Create(new StripeSettings()),
            Options.Create(new PayPalSettings()),
            Options.Create(new PaymobSettings { Enabled = true }),
            Substitute.For<ITenantPaymentGatewayContext>(),
            _currentKeyEncryption,
            Substitute.For<ILogger<PaymentGatewayResolver>>()
        );

        var act = async () =>
            await resolver.ResolveForTenantAsync(tenantId, CancellationToken.None);
        await act.Should()
            .NotThrowAsync(
                "a stale/corrupted tenant gateway secret must not crash gateway resolution for any payment operation"
            );

        var resolved = await resolver.ResolveForTenantAsync(tenantId, CancellationToken.None);
        resolved
            .Should()
            .BeSameAs(paymobGateway, "it must fall back to the platform default gateway");
    }
}
