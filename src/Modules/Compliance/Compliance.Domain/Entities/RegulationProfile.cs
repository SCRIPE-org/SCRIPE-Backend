using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// Represents a supported data protection regulation (GDPR, CCPA, LGPD, PDPA, etc.).
/// Seeded on startup — new regulations added via seeder, no code changes needed.
/// </summary>
public class RegulationProfile : AuditableEntity<Guid>
{
    /// <summary>Short code, e.g. "GDPR", "CCPA", "LGPD", "PDPA".</summary>
    [Required, MaxLength(20)]
    public string Code { get; set; } = null!;

    /// <summary>Full regulation name.</summary>
    [Required, MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>Jurisdiction identifier, e.g. "EU", "US-CA", "BR", "TH".</summary>
    [MaxLength(50)]
    public string? Jurisdiction { get; set; }

    /// <summary>Legal deadline for DSR response in days (GDPR=30, CCPA=45).</summary>
    public int DsrDeadlineDays { get; set; } = 30;

    /// <summary>
    /// JSON object of default retention periods per RetentionCategory.
    /// e.g. {"UserProfile": 1095, "AuditLogs": 1825, "LoginHistory": 365}
    /// Values are in days. -1 = indefinite.
    /// </summary>
    [MaxLength(5000)]
    public string? DefaultRetentionJson { get; set; }

    /// <summary>
    /// URL to the official regulation text or summary page.
    /// Shown to admins in the compliance dashboard.
    /// </summary>
    [MaxLength(500)]
    public string? ReferenceUrl { get; set; }

    /// <summary>
    /// Semantic version of the current active consent text (e.g. "1.0", "2.1").
    /// When this changes, ConsentExpiryJob flags all active consents as RequiresReConsent.
    /// GDPR Art. 7 — consent must be re-collected after material changes to terms.
    /// </summary>
    [MaxLength(50)]
    public string? CurrentConsentVersion { get; set; }

    /// <summary>Whether this regulation profile is available for tenants to select.</summary>
    public new bool IsActive { get; set; } = true;

    // Navigation
    public virtual ICollection<ConsentPurpose> Purposes { get; set; } = [];
}
