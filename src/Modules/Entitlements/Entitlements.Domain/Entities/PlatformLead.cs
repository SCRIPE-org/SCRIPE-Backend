using System.ComponentModel.DataAnnotations;

// FENCE: Future CRM/Leads
namespace Entitlements.Domain.Entities;

/// <summary>
/// Represents a sales lead submitted via the public contact-sales form or created by an admin.
///
/// Lifecycle: New â†’ Contacted â†’ Qualified â†’ Converted | Closed
///
/// Deduplication: same email+company within 7 days returns the existing lead ID.
/// Daily cap:     system-wide 1 000 leads/day (counted in the application layer).
/// Outbox:        lead creation fires a LeadSubmittedEvent via the Entitlements outbox.
///
/// Admin panel: list, detail, status transitions, convert deep-link (Phase 5).
///
/// Boundary note: this is a SCRIPE platform sales lead captured during signup/contact-sales.
/// It is not tenant CRM data. Future tenant Accounts, Contacts, Leads, Deals,
/// activities, and pipelines should live in a dedicated CRM module instead of
/// reusing this platform-sales entity.
/// </summary>
public class PlatformLead : AuditableEntity<Guid>
{
    // â”€â”€ Contact Info â”€â”€

    /// <summary>Company or organisation name provided by the prospect.</summary>
    [Required]
    [MaxLength(200)]
    public string CompanyName { get; set; } = string.Empty;

    /// <summary>Full name of the contact person.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [Required]
    [MaxLength(200)]
    public string ContactName { get; set; } = string.Empty;

    /// <summary>Business email address (used for deduplication).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [Required]
    [MaxLength(320)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Optional phone number.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(50)]
    public string? Phone { get; set; }

    /// <summary>
    /// The edition key the prospect expressed interest in (e.g. "enterprise", "erp_ultimate").
    /// Null when the form was submitted without a plan selection.
    /// </summary>
    [MaxLength(100)]
    public string? EditionKey { get; set; }

    /// <summary>Free-text message from the prospect (optional).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(4000)]
    public string? Message { get; set; }

    // â”€â”€ Lifecycle â”€â”€

    /// <summary>Current CRM status of this lead.</summary>
    public LeadStatus Status { get; set; } = LeadStatus.New;

    /// <summary>How this lead was created.</summary>
    public LeadSource Source { get; set; } = LeadSource.Website;

    /// <summary>UTC timestamp when the lead was first submitted.</summary>
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    // â”€â”€ Conversion â”€â”€

    /// <summary>UTC timestamp when the lead was converted to a tenant. Null = not converted.</summary>
    public DateTime? ConvertedAt { get; set; }

    /// <summary>
    /// Encrypted tenant ID of the tenant that was created when this lead was converted.
    /// Null when not yet converted.  Set by the admin manually or via the deep-link flow.
    /// </summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(200)]
    public string? ConvertedToTenantId { get; set; }

    // â”€â”€ Assignment / Notes â”€â”€

    /// <summary>
    /// ID of the admin who owns this lead.  Null = unassigned.
    /// Cross-module reference — stored as opaque Guid; resolved by display layer if needed.
    /// </summary>
    public Guid? AssignedToAdminId { get; set; }

    /// <summary>Internal sales notes added by admins.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(4000)]
    public new string? Notes { get; set; }

    // â”€â”€ Discovery Intelligence â”€â”€
    // Captured from the onboarding wizard discovery step (Q1/Q2/Q3).
    // Used by the sales team for lead qualification and scoring.
    // NEVER used for access control or pricing decisions — CRM data only.

    /// <summary>
    /// The category key the prospect selected in Discovery Q1 (e.g. "general", "erp", "healthcare").
    /// Null when Discovery Q1 was skipped or no categories existed.
    /// </summary>
    [MaxLength(100)]
    public string? BusinessType { get; set; }

    /// <summary>
    /// Team size band selected in Discovery Q2.
    /// Values: "solo", "2-10", "11-50", "51-200", "200+"
    /// Null when Discovery was skipped.
    /// </summary>
    [MaxLength(50)]
    public string? TeamSize { get; set; }

    /// <summary>
    /// Primary priority selected in Discovery Q3 (e.g. "analytics", "automation", "security").
    /// Null when Discovery was skipped.
    /// </summary>
    [MaxLength(100)]
    public string? PrimaryPriority { get; set; }

    /// <summary>
    /// For Enterprise ABM: link secondary leads from colleagues in the same company to the primary/parent lead.
    /// </summary>
    public Guid? ParentLeadId { get; set; }
    public virtual PlatformLead? ParentLead { get; set; }
}


/// <summary>CRM lifecycle status of a platform lead.</summary>
/// <summary>
/// Represents the LeadStatus type.
/// </summary>
public enum LeadStatus
{
    /// <summary>Freshly submitted, not yet reviewed.</summary>
    New = 1,

    /// <summary>Sales has made initial contact.</summary>
    Contacted = 2,

    /// <summary>Lead is qualified and actively evaluated.</summary>
    Qualified = 3,

    /// <summary>Converted to a paying tenant.</summary>
    Converted = 4,

    /// <summary>Closed without conversion (lost, duplicate, spam).</summary>
    Closed = 5,
}

/// <summary>How a platform lead was created.</summary>
/// <summary>
/// Represents the LeadSource type.
/// </summary>
public enum LeadSource
{
    /// <summary>Submitted via the public self-service contact-sales form.</summary>
    Website = 1,

    /// <summary>Created manually by a platform admin.</summary>
    Admin = 2,

    /// <summary>Imported in bulk (CSV / API).</summary>
    Import = 3,
}
