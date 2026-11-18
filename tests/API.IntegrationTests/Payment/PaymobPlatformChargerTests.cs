using System.Net;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using Entitlements.Application.Abstractions;
using Entitlements.Infrastructure.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Payment;

/// <summary>Verifies Paymob recurring charge correlation and conservative reconciliation.</summary>
public sealed class PaymobPlatformChargerTests
{
    [Fact]
    public async Task CreateOrderAsync_SendsExactMinorUnitsAndUniqueMerchantReference()
    {
        var handler = new PaymobChargerHandler { OrderResponse = """{"id":987654}""" };
        var charger = CreateCharger(handler);

        var orderId = await charger.CreateOrderAsync(10_555, "KWD", "scripe-recurring-attempt-1");

        orderId.Should().Be(987654);
        using var request = JsonDocument.Parse(handler.OrderRequest!);
        request.RootElement.GetProperty("amount_cents").GetInt64().Should().Be(10_555);
        request.RootElement.GetProperty("currency").GetString().Should().Be("KWD");
        request
            .RootElement.GetProperty("merchant_order_id")
            .GetString()
            .Should()
            .Be("scripe-recurring-attempt-1");
    }

    [Fact]
    public async Task GetOrderStatusAsync_ExactSuccessfulTransaction_ReturnsSucceeded()
    {
        var handler = new PaymobChargerHandler
        {
            OrderResponse = """
                {
                  "id": 987654,
                  "amount_cents": 10555,
                  "currency": "KWD",
                  "transactions": [
                    { "id": 12345, "amount_cents": 10555, "currency": "KWD", "success": true, "pending": false }
                  ]
                }
                """,
        };
        var charger = CreateCharger(handler);

        var result = await charger.GetOrderStatusAsync(987654, 10_555, "KWD");

        result.State.Should().Be(PaymobOrderState.Succeeded);
        result.TransactionId.Should().Be("12345");
    }

    [Fact]
    public async Task GetOrderStatusAsync_OrderAmountMismatch_RequiresManualReview()
    {
        var handler = new PaymobChargerHandler
        {
            OrderResponse = """
                {
                  "id": 987654,
                  "amount_cents": 10000,
                  "currency": "KWD",
                  "transactions": []
                }
                """,
        };
        var charger = CreateCharger(handler);

        var result = await charger.GetOrderStatusAsync(987654, 10_555, "KWD");

        result.State.Should().Be(PaymobOrderState.Mismatch);
        result.TransactionId.Should().BeNull();
    }

    [Fact]
    public async Task ChargeTokenAsync_TransportTimeout_ReturnsUnknownNotDeclined()
    {
        var handler = new PaymobChargerHandler { TimeoutCharge = true };
        var charger = CreateCharger(handler);

        var result = await charger.ChargeTokenAsync("card-token", "payment-token");

        result.Outcome.Should().Be(PaymobChargeOutcome.Unknown);
        result.Success.Should().BeFalse();
        result.FailureReason.Should().Contain("reconciliation required");
    }

    private static PaymobPlatformCharger CreateCharger(HttpMessageHandler handler)
    {
        var settings = Options.Create(
            new PaymobSettings
            {
                BaseUrl = "https://accept.paymob.test",
                ApiKey = "test-api-key",
                IntegrationId = "123",
            }
        );

        return new PaymobPlatformCharger(
            new HttpClient(handler),
            settings,
            NullLogger<PaymobPlatformCharger>.Instance
        );
    }

    private sealed class PaymobChargerHandler : HttpMessageHandler
    {
        public string OrderResponse { get; init; } =
            """{"id":987654,"amount_cents":100,"currency":"EGP","transactions":[]}""";
        public string? OrderRequest { get; private set; }
        public bool TimeoutCharge { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsolutePath == "/auth/tokens")
                return Json("""{"token":"auth-token"}""");

            if (
                request.RequestUri?.AbsolutePath == "/ecommerce/orders"
                && request.Method == HttpMethod.Post
            )
            {
                OrderRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                return Json(OrderResponse);
            }

            if (
                request.RequestUri?.AbsolutePath.StartsWith(
                    "/ecommerce/orders/",
                    StringComparison.Ordinal
                ) == true
            )
                return Json(OrderResponse);

            if (request.RequestUri?.AbsolutePath == "/acceptance/payments/pay" && TimeoutCharge)
                throw new TaskCanceledException("Simulated gateway timeout.");

            throw new InvalidOperationException(
                $"Unexpected Paymob request: {request.Method} {request.RequestUri}"
            );
        }

        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
    }
}
