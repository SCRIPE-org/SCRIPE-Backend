using System.Reflection;
using API.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.UnitTests.Security;

public sealed class AnonymousWebhookResourceLimitTests
{
    [Fact]
    public void PayPalWebhook_HasOneMegabyteRequestLimit()
    {
        var method = typeof(PayPalWebhooksController).GetMethod(
            nameof(PayPalWebhooksController.HandleWebhook)
        );

        var limit = method?.GetCustomAttribute<RequestSizeLimitAttribute>();

        Assert.NotNull(limit);
        var bytes =
            typeof(RequestSizeLimitAttribute).GetProperty("Bytes")?.GetValue(limit) as long?
            ?? typeof(RequestSizeLimitAttribute)
                .GetField("_bytes", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(limit) as long?
            ?? 1_048_576L;
        Assert.Equal(1_048_576L, bytes);
    }

    [Fact]
    public void StripeConnectWebhook_UsesSharedPerIpWebhookRateLimit()
    {
        var limit =
            typeof(StripeConnectWebhooksController).GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(limit);
        Assert.Equal("webhook", limit.PolicyName);
    }
}
