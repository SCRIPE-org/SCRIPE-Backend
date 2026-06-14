using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Backend-seeded, data-driven copy for the signup welcome screen.
/// A single active row (identified by <see cref="Key"/>, conventionally "default")
/// drives the headline, subcopy, primary CTA label, and the "trusted by" social-proof
/// counter. Bilingual (En/Ar) so the public welcome endpoint can localise by lang.
///
/// Seeded with production-look placeholder values so testers see the real layout now;
/// the values can be replaced with live copy later without code changes.
/// </summary>
public class SignupWelcomeContent : AuditableEntity<Guid>
{
    /// <summary>
    /// Stable slug used for idempotent upsert and to select the active row, e.g. "default".
    /// Must be unique.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Primary headline shown on the welcome screen (English).</summary>
    [Required]
    [MaxLength(200)]
    public string HeadlineEn { get; set; } = string.Empty;

    /// <summary>Primary headline shown on the welcome screen (Arabic).</summary>
    [Required]
    [MaxLength(200)]
    public string HeadlineAr { get; set; } = string.Empty;

    /// <summary>Supporting subcopy beneath the headline (English).</summary>
    [Required]
    [MaxLength(500)]
    public string SubcopyEn { get; set; } = string.Empty;

    /// <summary>Supporting subcopy beneath the headline (Arabic).</summary>
    [Required]
    [MaxLength(500)]
    public string SubcopyAr { get; set; } = string.Empty;

    /// <summary>Primary call-to-action button label (English).</summary>
    [Required]
    [MaxLength(100)]
    public string CtaLabelEn { get; set; } = string.Empty;

    /// <summary>Primary call-to-action button label (Arabic).</summary>
    [Required]
    [MaxLength(100)]
    public string CtaLabelAr { get; set; } = string.Empty;

    /// <summary>
    /// The "trusted by" social-proof count (e.g. 2400). Rendered alongside
    /// <see cref="TrustedByLabelEn"/> / <see cref="TrustedByLabelAr"/>.
    /// </summary>
    public int TrustedByCount { get; set; }

    /// <summary>Label rendered after the count, e.g. "teams run on SCRIPE" (English).</summary>
    [Required]
    [MaxLength(200)]
    public string TrustedByLabelEn { get; set; } = string.Empty;

    /// <summary>Label rendered after the count (Arabic).</summary>
    [Required]
    [MaxLength(200)]
    public string TrustedByLabelAr { get; set; } = string.Empty;

    /// <summary>
    /// If true, this row is system-seeded and is treated as protected from user deletion.
    /// </summary>
    public bool IsSystem { get; set; }
}
