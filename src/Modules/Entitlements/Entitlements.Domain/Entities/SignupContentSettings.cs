using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Singleton settings entity that controls whether the signup welcome screen
/// renders seeded (placeholder) data or live (real) customer data.
///
/// Only one row should ever exist (Key = "default"). The admin dashboard reads
/// and writes this row to flip the content mode without a code deployment.
/// </summary>
public class SignupContentSettings : AuditableEntity<Guid>
{
    /// <summary>
    /// Stable slug used for idempotent upsert. Always "default".
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Key { get; set; } = "default";

    /// <summary>
    /// Controls what the public welcome endpoint returns.
    ///   "Seeded"  → return all rows (placeholder + real); used during development
    ///   "Live"    → return only rows with IsRealData=true; used in production
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string ContentMode { get; set; } = "Seeded";
}
