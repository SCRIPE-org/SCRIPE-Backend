using API.Security;
using AstraFlow.Assertions;

namespace API.IntegrationTests.Security;

/// <summary>
/// Unit tests for the pure Cloudflare origin-verification decision logic.
/// Covers: enforcement off (dev), health bypass, fail-closed misconfig, missing/invalid
/// secret rejection, valid secret acceptance, and fixed-time comparison.
/// </summary>
public class CloudflareOriginVerifierTests
{
    private const string Secret = "super-secret-edge-value";

    [Fact]
    public void Decide_EnforcementOff_AlwaysAllowed()
    {
        CloudflareOriginVerifier
            .Decide(enforce: false, "/api/v1/anything", presentedSecret: null, expectedSecret: "")
            .Should()
            .Be(OriginVerificationDecision.Allowed);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/health/startup")]
    public void Decide_HealthProbe_BypassedEvenWithoutSecret(string path)
    {
        CloudflareOriginVerifier
            .Decide(enforce: true, path, presentedSecret: null, expectedSecret: Secret)
            .Should()
            .Be(OriginVerificationDecision.Bypassed);
    }

    [Fact]
    public void Decide_EnforceOnButNoServerSecret_FailsClosed()
    {
        // Misconfiguration must never silently allow traffic.
        CloudflareOriginVerifier
            .Decide(enforce: true, "/api/v1/x", presentedSecret: "anything", expectedSecret: "")
            .Should()
            .Be(OriginVerificationDecision.Rejected);
    }

    [Fact]
    public void Decide_MissingPresentedSecret_Rejected()
    {
        CloudflareOriginVerifier
            .Decide(enforce: true, "/api/v1/x", presentedSecret: null, expectedSecret: Secret)
            .Should()
            .Be(OriginVerificationDecision.Rejected);
    }

    [Fact]
    public void Decide_WrongSecret_Rejected()
    {
        CloudflareOriginVerifier
            .Decide(
                enforce: true,
                "/api/v1/x",
                presentedSecret: "wrong-value",
                expectedSecret: Secret
            )
            .Should()
            .Be(OriginVerificationDecision.Rejected);
    }

    [Fact]
    public void Decide_CorrectSecret_Allowed()
    {
        CloudflareOriginVerifier
            .Decide(enforce: true, "/api/v1/x", presentedSecret: Secret, expectedSecret: Secret)
            .Should()
            .Be(OriginVerificationDecision.Allowed);
    }

    [Fact]
    public void FixedTimeEquals_MatchesExactAndRejectsMismatchAndLengthDiff()
    {
        CloudflareOriginVerifier.FixedTimeEquals("abc", "abc").Should().BeTrue();
        CloudflareOriginVerifier.FixedTimeEquals("abc", "abd").Should().BeFalse();
        CloudflareOriginVerifier.FixedTimeEquals("abc", "abcd").Should().BeFalse();
    }

    [Theory]
    [InlineData("/health/live", true)]
    [InlineData("/health/ready", true)]
    [InlineData("/api/v1/auth/signup/pricing-context", false)]
    public void IsBypassPath_OnlyDocumentedHealthProbes(string path, bool expected)
    {
        CloudflareOriginVerifier.IsBypassPath(path).Should().Be(expected);
    }
}
