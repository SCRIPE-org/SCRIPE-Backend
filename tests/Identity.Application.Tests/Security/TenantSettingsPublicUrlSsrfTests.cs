using AstraFlow.Assertions;
using Identity.Application.Commands.Tenant;

namespace Identity.Application.Tests.Security;

/// <summary>
/// SSRF hardening regression tests for <see cref="TenantSettingsUrlRules"/> ensuring loopback,
/// RFC1918 private, link-local / cloud metadata, and IPv6 ULA targets are rejected while
/// valid public HTTPS URLs and relative stored-file paths remain permitted.
/// </summary>
public sealed class TenantSettingsPublicUrlSsrfTests
{
    [Theory]
    [InlineData("https://localhost/logo.png")]
    [InlineData("https://sub.localhost/logo.png")]
    [InlineData("https://127.0.0.1/logo.png")]
    [InlineData("https://127.1.2.3:8443/logo.png")]
    [InlineData("https://[::1]/logo.png")]
    [InlineData("https://10.0.0.1/logo.png")]
    [InlineData("https://172.16.0.1/logo.png")]
    [InlineData("https://172.31.255.254/logo.png")]
    [InlineData("https://192.168.1.10/logo.png")]
    [InlineData("https://169.254.169.254/latest/meta-data/")]
    [InlineData("https://[fe80::1]/logo.png")]
    [InlineData("https://[fc00::1]/logo.png")]
    [InlineData("https://[fd12:3456:789a::1]/logo.png")]
    [InlineData("https://[::ffff:127.0.0.1]/logo.png")]
    [InlineData("https://[::ffff:169.254.169.254]/logo.png")]
    [InlineData("https://metadata.google.internal/computeMetadata/v1/")]
    [InlineData("https://user:pass@cdn.scripe.org/logo.png")]
    [InlineData("file:///etc/passwd")]
    [InlineData("//evil.example/logo.png")]
    [InlineData("/assets/../etc/passwd")]
    [InlineData("/\\evil.example/logo.png")]
    public void IsSafePublicUrl_PrivateLoopbackMetadataAndUlaUrls_ShouldBeRejected(string url)
    {
        TenantSettingsUrlRules.IsSafePublicUrl(url).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("tenant-logos/club-badge.png")]
    [InlineData("/assets/tenant/logo.svg")]
    [InlineData("https://cdn.scripe.org/logos/club.png")]
    [InlineData("https://ahly.example.com/terms")]
    public void IsSafePublicUrl_PublicHttpsAndRelativePaths_ShouldBeAllowed(string? url)
    {
        TenantSettingsUrlRules.IsSafePublicUrl(url).Should().BeTrue();
    }
}
