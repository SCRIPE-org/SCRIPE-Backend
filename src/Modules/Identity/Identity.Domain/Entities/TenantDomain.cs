using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Represents a domain (auto-generated subdomain or custom domain) attached to a tenant.
/// Follows platform-grade multi-domain patterns (Shopify, Vercel, WordPress).
///
/// Auto-generated domains (Type = "auto") are created at tenant creation and cannot be deleted.
/// Custom domains (Type = "custom") require DNS verification before activation.
/// </summary>
public class TenantDomain : AuditableEntity<Guid>
{
    /// <summary>FK to the owning tenant.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Fully-qualified domain name, e.g. "acme.nexora.com" or "app.acme.com".
    /// Stored lowercase. Globally unique across all tenants.
    /// Must conform to RFC 1123 hostname rules (max 253 chars, labels max 63 chars).
    /// </summary>
    [Required]
    [MaxLength(253)]
    public string Domain { get; set; } = null!;

    /// <summary>
    /// Domain type:
    /// - "auto":   auto-generated at tenant creation ({code}.nexora.com), always verified, cannot be deleted.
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
    /// Tenants add: TXT _nexora-verify.{domain} = "nxr_{token}"
    /// </summary>
    [MaxLength(200)]
    public string? VerificationToken { get; set; }

    /// <summary>When the domain was verified via DNS.</summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>Who added this domain (admin user ID).</summary>
    public new Guid? CreatedBy { get; set; }

    // ── Navigation ──
    public virtual Tenant Tenant { get; set; } = null!;

    // ── Domain Validation Helpers ──

    /// <summary>Reserved subdomains that cannot be used as custom domains.</summary>
    public static readonly HashSet<string> ReservedPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "www", "mail", "ftp", "api", "admin", "localhost", "app",
        "dashboard", "portal", "auth", "login", "signup", "register",
        "static", "cdn", "assets", "docs", "help", "support",
        "billing", "status", "ns1", "ns2"
    };

    /// <summary>Validates RFC 1123 hostname format.</summary>
    public static bool IsValidDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain) || domain.Length > 253)
            return false;

        var labels = domain.Split('.');
        if (labels.Length < 2)
            return false;

        foreach (var label in labels)
        {
            if (string.IsNullOrEmpty(label) || label.Length > 63)
                return false;
            if (label.StartsWith('-') || label.EndsWith('-'))
                return false;
            if (!label.All(c => char.IsLetterOrDigit(c) || c == '-'))
                return false;
        }

        return true;
    }
}
