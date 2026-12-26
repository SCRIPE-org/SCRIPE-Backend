using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// Materialized current consent state per subject × purpose.
/// Updated every time a ConsentRecord is inserted.
/// Enables fast consent queries without scanning the full ledger.
/// The ledger (ConsentRecord) remains the source of truth for audit purposes.
/// </summary>
public class ConsentSnapshot : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }

    public SubjectType SubjectType { get; set; }

    /// <summary>ID of the User or CustomerAccount — NOT a FK (cross-module reference).</summary>
    public Guid SubjectId { get; set; }

    public Guid PurposeId { get; set; }

    /// <summary>Latest action for this subject × purpose combination.</summary>
    public ConsentAction CurrentAction { get; set; }

    /// <summary>Version of the privacy policy when consent was last recorded.</summary>
    public string ConsentVersion { get; set; } = "v1.0";

    /// <summary>When the current consent state was last updated.</summary>
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether re-consent is required (set by ConsentExpiryJob when policy version changes).
    /// </summary>
    public bool RequiresReConsent { get; set; }

    // Navigation
    public virtual ConsentPurpose Purpose { get; set; } = null!;
}
