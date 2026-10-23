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
/// (Pending â†’ Sent | Failed) are recorded as new columns only.
/// </summary>
public class LeadCommunicationLog : AuditableEntity<Guid>
{
    // â”€â”€ Parent Lead â”€â”€

    /// <summary>FK to <see cref="PlatformLead"/>.</summary>
    public Guid LeadId { get; set; }

    public virtual PlatformLead Lead { get; set; } = default!;

    // â”€â”€ Email Content â”€â”€

    [Core.Domain.Abstractions.AuditRedacted]
    public string Subject { get; set; } = string.Empty;

    /// <summary>Full branded HTML output from ScripeEmailTheme.Page(). Stored for audit replay.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string BodyHtml { get; set; } = string.Empty;

    /// <summary>Plain text version stripped from BodyHtml.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string BodyText { get; set; } = string.Empty;

    // â”€â”€ Sender â”€â”€

    public Guid SentByAdminId { get; set; }
    [Core.Domain.Abstractions.AuditRedacted]
    public string SentByAdminName { get; set; } = string.Empty;

    // â”€â”€ Recipient â”€â”€

    [Core.Domain.Abstractions.AuditRedacted]
    public string RecipientEmail { get; set; } = string.Empty;
    [Core.Domain.Abstractions.AuditRedacted]
    public string RecipientName { get; set; } = string.Empty;

    // â”€â”€ Delivery â”€â”€

    public DateTime SentAt { get; set; }
    public CommunicationLogStatus Status { get; set; } = CommunicationLogStatus.Pending;
    [Core.Domain.Abstractions.AuditRedacted]
    public string? ErrorMessage { get; set; }

    // â”€â”€ Template â”€â”€

    /// <summary>null = freeform compose. Non-null = template key e.g. "initial-contact".</summary>
    public string? TemplateKey { get; set; }

    // â”€â”€ Sender Role â”€â”€

    public EmailSenderRole SenderRole { get; set; } = EmailSenderRole.Sales;
}

/// <summary>Delivery status of a lead communication log entry.</summary>
/// <summary>
/// Represents the CommunicationLogStatus type.
/// </summary>
public enum CommunicationLogStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
}
