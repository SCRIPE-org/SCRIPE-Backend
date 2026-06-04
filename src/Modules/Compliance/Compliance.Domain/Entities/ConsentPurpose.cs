using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// A specific purpose for which consent can be granted or withdrawn.
/// Belongs to a RegulationProfile. Examples: Marketing, Analytics, ThirdPartySharing.
/// </summary>
public class ConsentPurpose : AuditableEntity<Guid>
{
    public Guid RegulationProfileId { get; set; }

    /// <summary>Machine key, e.g. "marketing", "analytics", "third_party_sharing".</summary>
    [Required, MaxLength(100)]
    public string Key { get; set; } = null!;

    /// <summary>Display name (EN).</summary>
    [Required, MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>Display name (AR).</summary>
    [MaxLength(200)]
    public string? NameAr { get; set; }

    /// <summary>Short description of what this purpose covers.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>AR description.</summary>
    [MaxLength(1000)]
    public string? DescriptionAr { get; set; }

    /// <summary>
    /// Legal basis for processing under this purpose.
    /// e.g. "consent", "legitimate_interest", "contract", "legal_obligation"
    /// </summary>
    [MaxLength(50)]
    public string LegalBasis { get; set; } = "consent";

    /// <summary>If true, consent for this purpose is mandatory — cannot be withdrawn.</summary>
    public bool IsRequired { get; set; }

    /// <summary>Display order in the consent UI.</summary>
    public int SortOrder { get; set; }

    public new bool IsActive { get; set; } = true;

    // Navigation
    public virtual RegulationProfile RegulationProfile { get; set; } = null!;
}
