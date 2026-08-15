using Core.Domain.Enums;

// FENCE: Future CRM/Leads
namespace Entitlements.Domain.Entities;

/// <summary>
/// Immutable audit record of an outbound email sent to a platform lead.
///
/// Every admin-composed or template-based email is stored here at send-time
/// for full audit replay and deliverability tracking.
///
/// Append-only: rows are NEVER updated or deleted. Status transitions
/// (Pending → Sent | Failed) are recorded as new columns only.
/// </summary>
public class LeadCommunicationLog : AuditableEntity<Guid>
{
    // ── Parent Lead ──

    /// <summary>FK to <see cref="PlatformLead"/>.</summary>
    public Guid LeadId { get; set; }

    public virtual PlatformLead Lead { get; set; } = default!;

    // ── Email Content ──

    public string Subject { get; set; } = string.Empty;

    /// <summary>Full branded HTML output from ScripeEmailTheme.Page(). Stored for audit replay.</summary>
    public string BodyHtml { get; set; } = string.Empty;

    /// <summary>Plain text version stripped from BodyHtml.</summary>
    public string BodyText { get; set; } = string.Empty;

    // ── Sender ──

    public Guid SentByAdminId { get; set; }
    public string SentByAdminName { get; set; } = string.Empty;

    // ── Recipient ──

    public string RecipientEmail { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;

    // ── Delivery ──

    public DateTime SentAt { get; set; }
    public CommunicationLogStatus Status { get; set; } = CommunicationLogStatus.Pending;
    public string? ErrorMessage { get; set; }

    // ── Template ──

    /// <summary>null = freeform compose. Non-null = template key e.g. "initial-contact".</summary>
    public string? TemplateKey { get; set; }

    // ── Sender Role ──

    public EmailSenderRole SenderRole { get; set; } = EmailSenderRole.Sales;
}

/// <summary>Delivery status of a lead communication log entry.</summary>
public enum CommunicationLogStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
}
