using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Data Processing Agreement — tracks DPA lifecycle between platform and tenants.
///
/// Features:
/// - Scriban template with tenant data auto-filled
/// - Digital acceptance via checkbox + timestamp
/// - Version tracking with diff support
/// - Auto-renewal notifications when DPA expires or T&C change
/// </summary>
public class DataProcessingAgreement : AuditableEntity<Guid>
{
    /// <summary>
    /// Tenant who this DPA applies to.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Version of the DPA (increments on each amendment).
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Title of the DPA document.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Full content of the DPA (rendered from template with tenant data).
    /// Stored as HTML for display, PDF generated on demand.
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Name of the Scriban template used to generate this DPA.
    /// </summary>
    [MaxLength(100)]
    public string? TemplateName { get; set; }

    /// <summary>
    /// Whether the tenant admin has digitally accepted this DPA.
    /// </summary>
    public bool IsAccepted { get; set; }

    /// <summary>
    /// Admin who accepted the DPA (digital signature equivalent).
    /// </summary>
    public Guid? AcceptedBy { get; set; }

    /// <summary>
    /// When the DPA was digitally accepted.
    /// </summary>
    public DateTime? AcceptedAt { get; set; }

    /// <summary>
    /// IP address at time of acceptance (legal proof).
    /// </summary>
    [MaxLength(50)]
    public string? AcceptanceIpAddress { get; set; }

    /// <summary>
    /// When this DPA expires (triggers renewal notification).
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Whether a renewal notification has been sent.
    /// </summary>
    public bool RenewalNotificationSent { get; set; }

    /// <summary>
    /// Previous version ID (for version history chain).
    /// </summary>
    public Guid? PreviousVersionId { get; set; }

    /// <summary>
    /// Whether this DPA is currently the active/latest version.
    /// </summary>
    public bool IsLatestVersion { get; set; } = true;
}
