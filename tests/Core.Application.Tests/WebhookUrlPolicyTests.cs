using AstraFlow.Assertions;
using Core.Application.Features.Webhooks;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// <see cref="WebhookUrlPolicy"/> is the single source of truth for the structural
/// (scheme + literal host) part of "is this a valid webhook URL" — introduced because the
/// frontend form, the backend creation/update validators, and
/// <c>WebhookDeliveryEngine.IsAllowedWebhookUrlAsync</c> previously disagreed on this exact
/// question (Integrations module audit finding). These tests pin the shared rule so the three
/// call sites can't silently drift apart again.
/// </summary>
public sealed class WebhookUrlPolicyTests
{
    [Theory]
    [InlineData("https://example.com/webhook")]
    [InlineData("https://api.example.com:8443/hooks/scripe")]
    public void IsStructurallyValid_ShouldAllow_PlainHttpsUrls(string url)
    {
        WebhookUrlPolicy.IsStructurallyValid(url).Should().BeTrue();
    }

    [Theory]
    [InlineData("http://example.com/webhook")] // not https
    [InlineData("ftp://example.com/webhook")] // not https
    [InlineData("not-a-url")] // not absolute
    [InlineData("")]
    [InlineData(null)]
    public void IsStructurallyValid_ShouldReject_NonHttpsOrMalformedUrls(string? url)
    {
        WebhookUrlPolicy.IsStructurallyValid(url).Should().BeFalse();
    }

    [Theory]
    [InlineData("https://localhost/webhook")]
    [InlineData("https://127.0.0.1/webhook")]
    [InlineData("https://0.0.0.0/webhook")]
    [InlineData("https://[::1]/webhook")]
    public void IsStructurallyValid_ShouldReject_AlwaysBlockedHosts_EvenUnderHttps(string url)
    {
        // Regression guard for the exact confirmed gap: the frontend/backend-creation side
        // used to allow "https://*" unconditionally (or even "http://localhost*" on the
        // frontend), while WebhookDeliveryEngine always rejected these hosts regardless of
        // scheme. Now both sides agree via this same policy.
        WebhookUrlPolicy.IsStructurallyValid(url).Should().BeFalse();
    }

    [Fact]
    public void TryValidate_ShouldReturnParsedUri_OnSuccess()
    {
        var ok = WebhookUrlPolicy.TryValidate("https://example.com/webhook", out var uri);

        ok.Should().BeTrue();
        uri.Should().NotBeNull();
        uri!.Host.Should().Be("example.com");
    }

    [Fact]
    public void TryValidate_ShouldReturnNullUri_WhenUrlIsNotParseable()
    {
        var ok = WebhookUrlPolicy.TryValidate("not-a-url", out var uri);

        ok.Should().BeFalse();
        uri.Should().BeNull();
    }

    [Fact]
    public void TryValidate_ShouldReturnFalse_WhenUrlParsesButHostIsBlocked()
    {
        // Contract note: `uri` is only meaningful when the return value is true — a blocked
        // host still parses successfully, so `uri` may be non-null here too. Callers must
        // gate on the bool, not on uri's nullability alone (WebhookDeliveryEngine does both,
        // defensively).
        var ok = WebhookUrlPolicy.TryValidate("https://localhost/webhook", out _);

        ok.Should().BeFalse();
    }
}
