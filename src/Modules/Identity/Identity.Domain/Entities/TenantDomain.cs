using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Represents a domain (auto-generated subdomain or custom domain) attached to a tenant.
/// Follows platform-grade multi-domain patterns (Shopify, Vercel, WordPress).
///
/// Auto-generated domains (Type = "auto") are created at tenant creation and cannot be deleted.
/// Custom domains (Type = "custom") require DNS verification before activation.
/// </summary>
public class TenantDomain : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>FK to the owning tenant.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Fully-qualified domain name, e.g. "acme.scripe.org" or "app.acme.com".
    /// Stored lowercase. Globally unique across all tenants.
    /// Must conform to RFC 1123 hostname rules (max 253 chars, labels max 63 chars).
    /// </summary>
    [Required]
    [MaxLength(253)]
    public string Domain { get; set; } = null!;

    /// <summary>
    /// Domain type:
    /// - "auto":   auto-generated at tenant creation ({code}.scripe.org), always verified, cannot be deleted.
    /// - "custom": user-added custom domain, requires DNS verification.
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string Type { get; set; } = "auto";

    /// <summary>Whether this is the primary/canonical domain for the tenant.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Whether DNS verification has been completed for this domain.</summary>
    public bool IsVerified { get; set; }

    /// <summary>
    /// 128-bit random token for DNS TXT record verification.
    /// Tenants add: TXT _scr-verify.{domain} = "scr_{token}"
    /// </summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? VerificationToken { get; set; }

    /// <summary>When the domain was verified via DNS.</summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>Consecutive failed periodic DNS ownership revalidation checks.</summary>
    public int RevalidationFailureCount { get; set; }

    /// <summary>UTC timestamp of the most recent periodic DNS ownership check attempt.</summary>
    public DateTime? LastRevalidatedAt { get; set; }

    /// <summary>UTC timestamp when consecutive DNS revalidation failures began (for grace tracking).</summary>
    public DateTime? RevalidationFailedSinceUtc { get; set; }

    /// <summary>Who added this domain (operational user ID).</summary>
    public new Guid? CreatedBy { get; set; }

    /// <summary>
    /// Target domain to redirect traffic to (e.g. "seif.com" or "www.seif.com").
    /// When null or empty, this domain directly serves the tenant workspace.
    /// </summary>
    [MaxLength(253)]
    public string? RedirectTo { get; set; }

    /// <summary>
    /// HTTP redirect status code: 301, 302, 307, or 308 (default: 308 Permanent Redirect).
    /// Only applicable when <see cref="RedirectTo"/> is set.
    /// </summary>
    public int? RedirectStatusCode { get; set; }

    /// <summary>
    /// Indicates whether this domain is configured to redirect to another domain.
    /// </summary>
    public bool IsRedirect => !string.IsNullOrWhiteSpace(RedirectTo);

    // ── Navigation ──
    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant Tenant { get; set; } = null!;

    // ── Domain Validation Helpers ──

    /// <summary>Supported redirect HTTP status codes (301, 302, 307, 308).</summary>
    public static readonly IReadOnlySet<int> AllowedRedirectStatusCodes = new HashSet<int>
    {
        301,
        302,
        307,
        308,
    };

    /// <summary>Checks whether the HTTP redirect status code is supported.</summary>
    public static bool IsValidRedirectStatusCode(int? code) =>
        code.HasValue && AllowedRedirectStatusCodes.Contains(code.Value);

    /// <summary>Reserved subdomains that cannot be used as custom domains.</summary>
    public static readonly IReadOnlySet<string> ReservedPrefixes = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "www",
        "mail",
        "ftp",
        "api",
        "admin",
        "localhost",
        "app",
        "dashboard",
        "portal",
        "auth",
        "login",
        "signup",
        "register",
        "static",
        "cdn",
        "assets",
        "docs",
        "help",
        "support",
        "billing",
        "status",
        "ns1",
        "ns2",
    };

    /// <summary>Non-routable, internal, or reserved top-level domains disallowed for tenant custom domains.</summary>
    private static readonly IReadOnlySet<string> DisallowedTopLevelDomains = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "localhost",
        "local",
        "localdomain",
        "internal",
        "arpa",
        "lan",
        "invalid",
        "test",
        "example",
    };

    /// <summary>
    /// Validates strict ASCII RFC 1123 public FQDN format, rejecting Unicode homographs,
    /// IP literals, numeric-only TLDs, and internal/non-routable hostnames.
    /// </summary>
    public static bool IsValidDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain) || domain.Length > 253)
            return false;

        if (System.Net.IPAddress.TryParse(domain, out _))
            return false;

        var labels = domain.Split('.');
        if (labels.Length < 2)
            return false;

        var tld = labels[^1];
        if (tld.Length < 2 || DisallowedTopLevelDomains.Contains(tld))
            return false;

        // Public DNS TLDs cannot be all-numeric (rejects IPv4-like strings such as 127.0.0.1).
        var tldHasAsciiLetter = false;
        foreach (var label in labels)
        {
            if (string.IsNullOrEmpty(label) || label.Length > 63)
                return false;
            if (label.StartsWith('-') || label.EndsWith('-'))
                return false;

            foreach (var c in label)
            {
                var isAsciiLower = c is >= 'a' and <= 'z';
                var isAsciiUpper = c is >= 'A' and <= 'Z';
                var isAsciiDigit = c is >= '0' and <= '9';
                if (!isAsciiLower && !isAsciiUpper && !isAsciiDigit && c != '-')
                    return false;
            }
        }

        foreach (var c in tld)
        {
            if ((c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z'))
            {
                tldHasAsciiLetter = true;
                break;
            }
        }

        return tldHasAsciiLetter;
    }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
