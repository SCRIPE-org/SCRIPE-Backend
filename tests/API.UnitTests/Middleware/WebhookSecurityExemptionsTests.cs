using System.Text;
using API.Middleware;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace API.UnitTests.Middleware;

/// <summary>
/// Regression tests verifying that Paymob and PayPal webhook endpoints preserve raw signed JSON
/// payloads through <see cref="InputSanitizationMiddleware"/> and bypass browser CSRF checks
/// via <see cref="CsrfOptions"/> while ordinary API routes remain sanitized and CSRF-protected.
/// </summary>
public sealed class WebhookSecurityExemptionsTests
{
    [Theory]
    [InlineData("/api/paymob-webhooks")]
    [InlineData("/api/paymob-webhooks?hmac=deadbeef")]
    [InlineData("/api/paypal-webhooks")]
    [InlineData("/api/stripe-webhooks")]
    [InlineData("/api/stripe-connect-webhooks")]
    public async Task InputSanitization_PreservesRawSignedWebhookPayloadByteForByte(string rawPath)
    {
        var pathAndQuery = rawPath.Split('?', 2);
        var payload =
            """{"type":"TRANSACTION","obj":{"description":"<script>alert(1)</script> merchant note","amount_cents":1500}}""";
        var receivedBody = string.Empty;

        var middleware = new InputSanitizationMiddleware(
            next: async ctx =>
            {
                using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
                receivedBody = await reader.ReadToEndAsync();
            },
            logger: NullLogger<InputSanitizationMiddleware>.Instance,
            options: new InputSanitizationOptions()
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = pathAndQuery[0];
        if (pathAndQuery.Length > 1)
            context.Request.QueryString = new QueryString("?" + pathAndQuery[1]);
        context.Request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(payload);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;

        await middleware.InvokeAsync(context);

        receivedBody.Should().Be(payload);
    }

    [Fact]
    public async Task InputSanitization_StillStripsHtmlOnNonWebhookRoute()
    {
        var payload = """{"note":"<script>alert(1)</script>safe"}""";
        var receivedBody = string.Empty;

        var middleware = new InputSanitizationMiddleware(
            next: async ctx =>
            {
                using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
                receivedBody = await reader.ReadToEndAsync();
            },
            logger: NullLogger<InputSanitizationMiddleware>.Instance,
            options: new InputSanitizationOptions()
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/v1/orders";
        context.Request.ContentType = "application/json";
        var bytes = Encoding.UTF8.GetBytes(payload);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;

        await middleware.InvokeAsync(context);

        receivedBody.Should().NotContain("<script>");
        receivedBody.Should().Contain("safe");
    }

    [Theory]
    [InlineData("/api/paymob-webhooks")]
    [InlineData("/api/paypal-webhooks")]
    public async Task CsrfMiddleware_AllowsExternalCrossSiteWebhookPostWithoutCsrfToken(string path)
    {
        var nextCalled = false;
        var middleware = new CsrfMiddleware(
            next: _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            logger: NullLogger<CsrfMiddleware>.Instance,
            options: new CsrfOptions { HmacSecret = new string('s', 40) }
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = path;
        context.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        context.Request.Headers["Origin"] = "https://external-gateway.example.com";
        context.Request.ContentType = "application/json";

        await middleware.InvokeAsync(context);

        nextCalled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task CsrfMiddleware_StillBlocksUntrustedOriginOnStandardApiRoute()
    {
        var nextCalled = false;
        var middleware = new CsrfMiddleware(
            next: _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            logger: NullLogger<CsrfMiddleware>.Instance,
            options: new CsrfOptions { HmacSecret = new string('s', 40) }
        );

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/v1/orders";
        context.Request.Headers["Sec-Fetch-Site"] = "cross-site";
        context.Request.Headers["Origin"] = "https://evil.example.com";

        await middleware.InvokeAsync(context);

        nextCalled.Should().BeFalse();
        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }
}
