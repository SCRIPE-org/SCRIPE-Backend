using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace API.Security;

/// <summary>The outcome of evaluating a request against Cloudflare origin verification.</summary>
/// <summary>
/// Represents the OriginVerificationDecision type.
/// </summary>
public enum OriginVerificationDecision
{
    /// <summary>Request may proceed and CF/proxy headers may be trusted downstream.</summary>
    Allowed,

    /// <summary>Documented health probe â€” allowed through WITHOUT trusting edge headers.</summary>
    Bypassed,

    /// <summary>Missing/invalid secret (or server misconfigured) â€” must be rejected (403).</summary>
    Rejected,
}

/// <summary>
/// Pure decision logic for Cloudflare origin verification (no ASP.NET dependencies beyond
/// PathString, so it is trivially unit-testable). The middleware is a thin wrapper.
///
/// Security properties:
///  â€¢ Fixed-time secret comparison (no early-exit timing oracle).
///  â€¢ Fail-closed: if enforcement is on but the server secret is unset, every non-health
///    request is Rejected (never silently allowed).
///  â€¢ Only an explicit, documented set of health probe paths may bypass.
///  â€¢ The secret is never returned, logged, or echoed.
/// </summary>
public static class CloudflareOriginVerifier
{
    /// <summary>
    /// Health probe paths that bypass origin verification. Render hits these DIRECTLY
    /// (not through Cloudflare), so they cannot carry the edge-injected secret header.
    /// Keep this list documented in the ops guide.
    /// </summary>
    public static readonly string[] BypassPaths =
    [
        "/health/live",
        "/health/ready",
        "/health/startup",
    ];

    public static bool IsBypassPath(PathString path) =>
        BypassPaths.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Decide whether a request passes origin verification.
    /// </summary>
    /// <param name="enforce">
    /// True in production (RequireCloudflareOriginVerification). When false (local dev),
    /// every request is Allowed so development never breaks.
    /// </param>
    /// <param name="path">The request path â€” documented health probes bypass verification.</param>
    /// <param name="presentedSecret">The value of the origin-verification header on the request.</param>
    /// <param name="expectedSecret">The configured server secret (from env/secret store).</param>
    public static OriginVerificationDecision Decide(
        bool enforce,
        PathString path,
        string? presentedSecret,
        string? expectedSecret)
    {
        if (!enforce)
            return OriginVerificationDecision.Allowed;

        if (IsBypassPath(path))
            return OriginVerificationDecision.Bypassed;

        // Fail-closed: enforcement on but no server secret configured â‡’ reject everything.
        if (string.IsNullOrEmpty(expectedSecret))
            return OriginVerificationDecision.Rejected;

        if (string.IsNullOrEmpty(presentedSecret))
            return OriginVerificationDecision.Rejected;

        return FixedTimeEquals(presentedSecret, expectedSecret)
            ? OriginVerificationDecision.Allowed
            : OriginVerificationDecision.Rejected;
    }

    /// <summary>
    /// Constant-time string comparison. Returns false for length mismatch without leaking
    /// per-character timing (delegates to <see cref="CryptographicOperations.FixedTimeEquals(System.ReadOnlySpan{byte}, System.ReadOnlySpan{byte})"/>).
    /// </summary>
    public static bool FixedTimeEquals(string a, string b)
    {
        var left = Encoding.UTF8.GetBytes(a);
        var right = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
