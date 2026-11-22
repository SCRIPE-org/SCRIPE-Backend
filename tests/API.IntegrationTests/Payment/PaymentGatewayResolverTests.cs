using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Payment;

public sealed class PaymentGatewayResolverTests
{
    [Fact]
    public void DefaultGatewayType_DefaultSettings_ReturnsPaymob()
    {
        var resolver = CreateResolver(
            new PaymentGatewaySettings(),
            new StripeSettings { Enabled = true },
            new PaymobSettings { Enabled = true }
        );

        resolver.DefaultGatewayType.Should().Be(PaymentGatewayType.Paymob);
    }

    [Fact]
    public void GetEnabledGateways_WhenPaymobAndStripeEnabled_ReturnsPaymobFirstStripeSecond()
    {
        var resolver = CreateResolver(
            new PaymentGatewaySettings { DefaultGateway = "Paymob", PaymobEnabled = true },
            new StripeSettings { Enabled = true },
            new PaymobSettings { Enabled = true }
        );

        resolver
            .GetEnabledGateways()
            .Should()
            .StartWith([PaymentGatewayType.Paymob, PaymentGatewayType.Stripe]);
    }

    [Fact]
    public void DefaultGatewayType_WhenConfiguredValueInvalid_FallsBackToPaymob()
    {
        var resolver = CreateResolver(
            new PaymentGatewaySettings { DefaultGateway = "InvalidGateway" },
            new StripeSettings { Enabled = true },
            new PaymobSettings { Enabled = true }
        );

        resolver.DefaultGatewayType.Should().Be(PaymentGatewayType.Paymob);
    }

    private static PaymentGatewayResolver CreateResolver(
        PaymentGatewaySettings gatewaySettings,
        StripeSettings stripeSettings,
        PaymobSettings paymobSettings
    )
    {
        var services = new ServiceCollection().BuildServiceProvider();

        return new PaymentGatewayResolver(
            services,
            Options.Create(gatewaySettings),
            Options.Create(stripeSettings),
            Options.Create(new PayPalSettings()),
            Options.Create(paymobSettings),
            new FakeTenantPaymentGatewayContext(),
            new FakeIdEncryptionService(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PaymentGatewayResolver>.Instance
        );
    }

    private sealed class FakeTenantPaymentGatewayContext : ITenantPaymentGatewayContext
    {
        public bool HasOverride => false;
        public PaymentGatewayType GatewayType => PaymentGatewayType.Manual;
        public string ClientId => string.Empty;
        public string SecretKey => string.Empty;
        public string WebhookId => string.Empty;

        public void SetOverride(
            PaymentGatewayType type,
            string clientId,
            string secretKey,
            string webhookId
        ) { }

        public void Clear() { }
    }

    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString();

        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            Guid.TryParse(encryptedId, out var id) ? id : null;

        public string EncryptInt(int id) => id.ToString();

        public int DecryptInt(string encryptedId) => int.Parse(encryptedId);

        public string EncryptString(string plainText) => plainText;

        public string DecryptString(string encryptedText) => encryptedText;
    }
}
