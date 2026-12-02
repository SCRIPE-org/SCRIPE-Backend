using API.Security;
using AstraFlow.Assertions;

namespace API.IntegrationTests.Security;

/// <summary>
/// Unit tests for the hardened production CORS origin matcher.
/// Covers valid origins, wildcard subdomains, and lookalike/scheme/credential rejections.
/// </summary>
public class CorsOriginValidatorTests
{
    private static readonly string[] Allowed =
    [
        "https://scripe.org",
        "https://www.scripe.org",
        "https://admin.scripe.org",
        "https://*.admin.scripe.org",
    ];

    [Theory]
    [InlineData("https://scripe.org")]
    [InlineData("https://www.scripe.org")]
    [InlineData("https://admin.scripe.org")]
    [InlineData("https://acme.admin.scripe.org")]
    public void IsAllowed_ValidOrigins_True(string origin)
    {
        CorsOriginValidator.IsAllowed(origin, Allowed).Should().BeTrue();
    }

    [Theory]
    [InlineData("https://a.b.admin.scripe.org")] // multi-level subdomain rejected (single-label wildcard)
    [InlineData("https://x.y.z.admin.scripe.org")] // multi-level subdomain rejected
    [InlineData("https://admin.scripe.org.evil.com")] // different registrable domain
    [InlineData("https://evil-admin.scripe.org")] // no label boundary
    [InlineData("https://scripe.org.evil.com")] // suffix lookalike
    [InlineData("http://admin.scripe.org")] // not https
    [InlineData("https://user:pass@admin.scripe.org")] // embedded credentials
    [InlineData("https://evil.com")] // unrelated
    [InlineData("https://admin.scripe.org:8443")] // non-default port on wildcard base apex (not exact)
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowed_InvalidOrLookalikeOrigins_False(string? origin)
    {
        CorsOriginValidator.IsAllowed(origin, Allowed).Should().BeFalse();
    }

    [Fact]
    public void MatchesAnyEntry_WildcardEnforcesSingleSubdomainLabel()
    {
        var singleLabel = new Uri("https://acme.admin.scripe.org");
        var multiLabel = new Uri("https://a.b.admin.scripe.org");
        CorsOriginValidator
            .MatchesAnyEntry(
                "https://acme.admin.scripe.org",
                singleLabel,
                ["https://*.admin.scripe.org"],
                allowHttp: false
            )
            .Should()
            .BeTrue();
        CorsOriginValidator
            .MatchesAnyEntry(
                "https://a.b.admin.scripe.org",
                multiLabel,
                ["https://*.admin.scripe.org"],
                allowHttp: false
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void IsAllowed_NoConfiguredOrigins_False()
    {
        CorsOriginValidator.IsAllowed("https://scripe.org", []).Should().BeFalse();
        CorsOriginValidator.IsAllowed("https://scripe.org", null).Should().BeFalse();
    }
}
