using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Junction table binding an Edition to a Feature with a specific value override.
/// Example: Edition "Pro" → Feature "Identity.MaxAdmins" → Value "25".
/// </summary>
public class EditionFeature : Entity<Guid>
{
    public Guid EditionId { get; set; }
    public Guid FeatureId { get; set; }

    /// <summary>String-encoded value, interpreted according to Feature.ValueType.</summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = null!;

    // ── Navigation ──
    public Edition Edition { get; set; } = null!;
    public Feature Feature { get; set; } = null!;
}
