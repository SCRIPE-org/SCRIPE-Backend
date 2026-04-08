using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Granular consent record with version tracking per purpose per user.
///
/// Rules:
/// - Consent withdrawal is immediate and irrevocable for that version
/// - New T&C version requires re-consent (old grants auto-expire)
/// - All consent changes logged to audit trail
/// - IP address recorded at grant time for legal compliance
/// </summary>
public class ConsentRecord : AuditableEntity<Guid>
{
    /// <summary>
    /// Tenant context for this consent record.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// User who granted/withdrew consent. Null for anonymous/pre-registration.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// Admin who granted/withdrew consent (if the subject is an admin).
    /// </summary>
    public Guid? AdminId { get; set; }

    /// <summary>
    /// Email of the consenting party (for pre-registration scenarios).
    /// </summary>
    [MaxLength(200)]
    public string? SubjectEmail { get; set; }

    /// <summary>
    /// Purpose of consent (e.g., "marketing_emails", "analytics", "data_sharing", "third_party_integration").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Purpose { get; set; } = string.Empty;

    /// <summary>
    /// Version number of the T&C for this purpose. Increments when policy changes.
    /// A new T&C version auto-expires previous grants and requires re-consent.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Current consent status.
    /// </summary>
    public ConsentStatus Status { get; set; } = ConsentStatus.Granted;

    /// <summary>
    /// When consent was granted.
    /// </summary>
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When consent was withdrawn (null if still active).
    /// </summary>
    public DateTime? WithdrawnAt { get; set; }

    /// <summary>
    /// IP address recorded at consent grant time (legal requirement).
    /// </summary>
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent / browser info at consent grant time.
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// URL to the specific version of the privacy policy / T&C document.
    /// </summary>
    [MaxLength(500)]
    public string? PolicyDocumentUrl { get; set; }

    /// <summary>
    /// Additional context or notes about the consent action.
    /// </summary>
    [MaxLength(1000)]
    public string? Notes { get; set; }
}
