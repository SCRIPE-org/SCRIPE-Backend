using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Domain lookup entity for edition categories used to group editions in plan lists.
/// Supports bilingual display names (En/Ar) and system-seeded flags.
/// </summary>
public class EditionCategory : AuditableEntity<Guid>
{
    /// <summary>
    /// Unique name slug for the category (e.g. "general", "erp", "healthcare").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// English display name.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string DisplayNameEn { get; set; } = string.Empty;

    /// <summary>
    /// Arabic display name.
    /// </summary>
    [MaxLength(200)]
    public string? DisplayNameAr { get; set; }

    /// <summary>
    /// Optional description of the category (English).
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Arabic description of the category for bilingual onboarding UI.
    /// </summary>
    [MaxLength(500)]
    public string? DescriptionAr { get; set; }

    /// <summary>
    /// Lucide icon name for this category (e.g. "building-2", "heart-pulse", "factory").
    /// The frontend uses this to render a dynamic icon without hardcoding by slug.
    /// See: https://lucide.dev/icons/
    /// </summary>
    [MaxLength(50)]
    public string? IconKey { get; set; }

    /// <summary>
    /// Custom sort order when displaying groups.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// If true, this is a system-level category that cannot be deleted by users.
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// The editions belonging to this category.
    /// </summary>
    public virtual ICollection<Edition> Editions { get; set; } = new List<Edition>();

    /// <summary>
    /// Onboarding questions scoped to this category (null EditionCategoryId = global questions).
    /// </summary>
    public virtual ICollection<OnboardingQuestion> OnboardingQuestions { get; set; } =
        new List<OnboardingQuestion>();
}
