using System.Net;
using System.Text;
using AstraFlow.Assertions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class PayPalPaymentGatewayWebhookParsingTests
{
    [Fact]
    public async Task VerifyWebhookAsync_SeparatesNotificationSaleRefundAndSubscriptionIdentifiers()
    {
        using var http = new HttpClient(new PayPalVerificationHandler());
        var settings = Options.Create(
            new PayPalSettings
            {
                Enabled = true,
                ClientId = "test-client",
                ClientSecret = "test-secret",
                WebhookId = "test-webhook",
            }
        );
        var context = Substitute.For<ITenantPaymentGatewayContext>();
        var paypalClient = new PayPalHttpClient(
            http,
            settings,
            context,
            Substitute.For<ILogger<PayPalHttpClient>>()
        );
        var gateway = new PayPalPaymentGateway(
            paypalClient,
            settings,
            Substitute.For<IGatewayPriceMappingRepository>(),
            Substitute.For<IEntitlementsUnitOfWork>(),
            Substitute.For<ILogger<PayPalPaymentGateway>>()
        );
        const string signatureHeaders = """
            {"transmission_id":"transmission","transmission_time":"2026-01-01T00:00:00Z","cert_url":"https://paypal.example/cert","auth_algo":"SHA256withRSA","transmission_sig":"signature"}
            """;

        var sale = await gateway.VerifyWebhookAsync(
            """
            {"id":"notification-sale","event_type":"PAYMENT.SALE.COMPLETED","resource":{"id":"sale-1","billing_agreement_id":"subscription-1","amount":{"total":"125.00","currency":"EUR"}}}
            """,
            signatureHeaders
        );
        var refund = await gateway.VerifyWebhookAsync(
            """
            {"id":"notification-refund","event_type":"PAYMENT.SALE.REFUNDED","resource":{"id":"refund-1","sale_id":"sale-1","amount":{"total":"25.00","currency":"EUR"}}}
            """,
            signatureHeaders
        );

        sale.IsValid.Should().BeTrue();
        sale.EventId.Should().Be("notification-sale");
        sale.Metadata["paypal_sale_id"].Should().Be("sale-1");
        sale.Metadata["paypal_subscription_id"].Should().Be("subscription-1");
        sale.Metadata["amount"].Should().Be("125.00");
        sale.Metadata["currency"].Should().Be("EUR");

        refund.IsValid.Should().BeTrue();
        refund.EventId.Should().Be("notification-refund");
        refund.Metadata["paypal_refund_id"].Should().Be("refund-1");
        refund.Metadata["paypal_sale_id"].Should().Be("sale-1");
        refund.Metadata["amount"].Should().Be("25.00");
        refund.Metadata["currency"].Should().Be("EUR");
    }

    private sealed class PayPalVerificationHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var body = request.RequestUri?.AbsolutePath switch
            {
                "/v1/oauth2/token" => "{\"access_token\":\"test-token\",\"expires_in\":3600}",
                "/v1/notifications/verify-webhook-signature" =>
                    "{\"verification_status\":\"SUCCESS\"}",
                _ => "{}",
            };
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json"),
                    RequestMessage = request,
                }
            );
        }
    }
}
