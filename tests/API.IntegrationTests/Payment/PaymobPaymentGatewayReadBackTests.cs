using System.Net;
using System.Text;
using AstraFlow.Assertions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Payment;

public sealed class PaymobPaymentGatewayReadBackTests
{
    [Fact]
    public async Task GetCheckoutSessionAsync_PaidOrder_ReturnsCompletePaidGatewayInfo()
    {
        var pendingSessionId = Guid.NewGuid();
        var gateway = CreateGateway(
            $$"""
            {
              "id": 987654321,
              "merchant_order_id": "{{pendingSessionId}}",
              "amount_cents": 150000,
              "paid_amount_cents": 150000,
              "currency": "EGP",
              "order_url": "https://accept.paymob.test/order/987654321",
              "extra": {
                "checkoutFlow": "direct_signup",
                "editionId": "edition_enc",
                "billingCycle": "Monthly",
                "currency": "EGP"
              },
              "transactions": [
                {
                  "id": 123456,
                  "amount_cents": 150000,
                  "currency": "EGP",
                  "success": true,
                  "pending": false,
                  "token": "card_token_123"
                }
              ]
            }
            """
        );

        var result = await gateway.GetCheckoutSessionAsync("987654321");

        result.Should().NotBeNull();
        result!.SessionId.Should().Be("987654321");
        result.Status.Should().Be("complete");
        result.PaymentStatus.Should().Be("paid");
        result.Mode.Should().Be("payment");
        result.Currency.Should().Be("EGP");
        result.AmountTotal.Should().Be(1500m);
        result.GatewaySubscriptionId.Should().Be("987654321");
        result.GatewayPaymentIntentId.Should().Be("123456");
        result.GatewayCustomerId.Should().Be("card_token_123");
        result.Metadata["merchant_order_id"].Should().Be(pendingSessionId.ToString());
        result.Metadata["payment_gateway"].Should().Be("Paymob");
        result.Metadata["paymob_order_id"].Should().Be("987654321");
        result.Metadata["paymob_transaction_id"].Should().Be("123456");
        result.Metadata["checkoutFlow"].Should().Be("direct_signup");
    }

    [Fact]
    public async Task GetCheckoutSessionAsync_UnpaidOrder_ReturnsOpenUnpaidGatewayInfo()
    {
        var gateway = CreateGateway(
            """
            {
              "id": 987654322,
              "merchant_order_id": "2a0c7f26-85d0-4d89-a8c6-6c67a27a3931",
              "amount_cents": 99900,
              "paid_amount_cents": 0,
              "currency": "SAR",
              "transactions": []
            }
            """
        );

        var result = await gateway.GetCheckoutSessionAsync("987654322");

        result.Should().NotBeNull();
        result!.Status.Should().Be("open");
        result.PaymentStatus.Should().Be("unpaid");
        result.Currency.Should().Be("SAR");
        result.AmountTotal.Should().Be(999m);
        result.GatewayPaymentIntentId.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCheckoutSessionAsync_PartialSuccessfulTransaction_RemainsOpenAndUnpaid()
    {
        var gateway = CreateGateway(
            """
            {
              "id": 987654323,
              "merchant_order_id": "2a0c7f26-85d0-4d89-a8c6-6c67a27a3931",
              "amount_cents": 150000,
              "paid_amount_cents": 50000,
              "currency": "EGP",
              "transactions": [
                {
                  "id": 123457,
                  "amount_cents": 50000,
                  "currency": "EGP",
                  "success": true,
                  "pending": false,
                  "token": "partial_card_token"
                }
              ]
            }
            """
        );

        var result = await gateway.GetCheckoutSessionAsync("987654323");

        result.Should().NotBeNull();
        result!.Status.Should().Be("open");
        result.PaymentStatus.Should().Be("unpaid");
        result.AmountTotal.Should().Be(1500m);
        result.GatewayPaymentIntentId.Should().BeEmpty();
        result.GatewayCustomerId.Should().BeEmpty();
    }

    [Fact]
    public void GetHmac_TenantOverride_PrefersDedicatedWebhookSecret()
    {
        var settings = Options.Create(
            new PaymobSettings
            {
                Enabled = true,
                ApiKey = "platform_api_key",
                HmacSecret = "platform_hmac",
                IntegrationId = "123",
                IframeId = "456",
            }
        );
        var context = new FakeTenantPaymentGatewayContext(
            hasOverride: true,
            secretKey: "tenant_api_secret",
            webhookId: "tenant_webhook_hmac"
        );
        var client = new PaymobHttpClient(
            new HttpClient(new PaymobReadBackHandler("{}")),
            settings,
            context,
            NullLogger<PaymobHttpClient>.Instance
        );

        client.GetHmac().Should().Be("tenant_webhook_hmac");
    }

    [Fact]
    public void GetHmac_LegacyTenantOverride_FallsBackToSecretKey()
    {
        var settings = Options.Create(
            new PaymobSettings
            {
                Enabled = true,
                ApiKey = "platform_api_key",
                HmacSecret = "platform_hmac",
                IntegrationId = "123",
                IframeId = "456",
            }
        );
        var context = new FakeTenantPaymentGatewayContext(
            hasOverride: true,
            secretKey: "legacy_tenant_hmac",
            webhookId: string.Empty
        );
        var client = new PaymobHttpClient(
            new HttpClient(new PaymobReadBackHandler("{}")),
            settings,
            context,
            NullLogger<PaymobHttpClient>.Instance
        );

        client.GetHmac().Should().Be("legacy_tenant_hmac");
    }

    private static PaymobPaymentGateway CreateGateway(string orderResponse)
    {
        var handler = new PaymobReadBackHandler(orderResponse);
        var httpClient = new HttpClient(handler);
        var settings = Options.Create(
            new PaymobSettings
            {
                Enabled = true,
                ApiKey = "test_api_key",
                HmacSecret = "test_hmac",
                IntegrationId = "123",
                IframeId = "456",
                SupportedCurrencies = ["EGP", "SAR"],
            }
        );
        var paymobClient = new PaymobHttpClient(
            httpClient,
            settings,
            new FakeTenantPaymentGatewayContext(),
            NullLogger<PaymobHttpClient>.Instance
        );

        return new PaymobPaymentGateway(
            paymobClient,
            settings,
            NullLogger<PaymobPaymentGateway>.Instance
        );
    }

    private sealed class PaymobReadBackHandler(string orderResponse) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsolutePath == "/auth/tokens")
            {
                return JsonResponse("""{"token":"auth_token"}""");
            }

            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri?.AbsolutePath.Should().StartWith("/ecommerce/orders/");
            request.Headers.Authorization?.Scheme.Should().Be("Bearer");
            request.Headers.Authorization?.Parameter.Should().Be("auth_token");
            return JsonResponse(orderResponse);
        }

        private static Task<HttpResponseMessage> JsonResponse(string json) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                }
            );
    }

    private sealed class FakeTenantPaymentGatewayContext(
        bool hasOverride = false,
        string secretKey = "",
        string webhookId = ""
    ) : ITenantPaymentGatewayContext
    {
        public bool HasOverride => hasOverride;
        public PaymentGatewayType GatewayType => PaymentGatewayType.Paymob;
        public string ClientId => string.Empty;
        public string SecretKey => secretKey;
        public string WebhookId => webhookId;

        public void SetOverride(
            PaymentGatewayType type,
            string clientId,
            string configuredSecretKey,
            string configuredWebhookId
        ) { }

        public void Clear() { }
    }
}
