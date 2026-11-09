namespace Identity.Application.Abstractions;

/// <summary>
/// Result of a server-side DNS verification attempt.
/// </summary>
public sealed record DnsVerificationResult(
    bool IsVerified,
    bool TxtRecordFound,
    bool CnameRecordFound,
    string? ResolvedValue,
    string? FailureReason
);

/// <summary>
/// Service contract for verifying DNS configuration (TXT ownership and CNAME routing)
/// for custom tenant domains.
/// </summary>
public interface IDnsVerificationService
{
    /// <summary>
    /// Performs live DNS resolution against public DNS-over-HTTPS (DoH) servers
    /// to verify domain ownership and routing.
    /// </summary>
    /// <param name="domain">The domain name under verification (e.g. "company.com" or "sub.company.com").</param>
    /// <param name="verificationToken">The expected verification token value.</param>
    /// <param name="verificationPrefix">The TXT record prefix (e.g. "_scr-verify").</param>
    /// <param name="cnameTarget">The expected CNAME target (e.g. "admin.scripe.org").</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="DnsVerificationResult"/> detailing whether verification succeeded.</returns>
    Task<DnsVerificationResult> VerifyDomainAsync(
        string domain,
        string verificationToken,
        string verificationPrefix,
        string cnameTarget,
        CancellationToken ct = default
    );
}
