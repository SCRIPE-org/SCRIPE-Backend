using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Audit log for manually sent emails — tracks who sent what to whom and when.
/// </summary>
public class SentEmailLog : AuditableEntity<Guid>
{
    /// <summary>
    /// Tenant scoping ID.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Recipient email address.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string To { get; set; } = null!;

    /// <summary>
    /// Email subject line.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Subject { get; set; } = null!;

    /// <summary>
    /// Email body (HTML).
    /// </summary>
    [Required]
    [AuditRedacted]
    public string Body { get; set; } = null!;

    /// <summary>
    /// Delivery status: Pending, Sent, Failed
    /// </summary>
    public EmailDeliveryStatus Status { get; set; } = EmailDeliveryStatus.Pending;

    /// <summary>
    /// When the email was actually sent (null if still pending).
    /// </summary>
    public DateTime? SentAt { get; set; }

    /// <summary>
    /// When this email is scheduled to be sent.
    /// Emails won't be picked up by the background worker until this time.
    /// </summary>
    public DateTime ScheduledAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Error message if delivery failed.
    /// </summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// User who triggered this email send.
    /// </summary>
    public Guid SentByUserId { get; set; }

    /// <summary>
    /// Template key used (null if freeform).
    /// </summary>
    [MaxLength(100)]
    public string? TemplateKey { get; set; }

    /// <summary>
    /// Recipient type for an operational user, a customer account, or a custom address.
    /// </summary>
    public RecipientType RecipientType { get; set; }

    /// <summary>
    /// ID of the operational user or customer account, or null for a custom address.
    /// </summary>
    public Guid? RecipientId { get; set; }

    /// <summary>
    /// CC recipients (comma-separated email addresses).
    /// </summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? Cc { get; set; }

    /// <summary>
    /// BCC recipients (comma-separated email addresses).
    /// </summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? Bcc { get; set; }

    /// <summary>
    /// Number of retry/resend attempts for this email.
    /// </summary>
    public int RetryCount { get; set; }

    /// <summary>
    /// ID of the original email if this is a resend/retry.
    /// </summary>
    public Guid? OriginalEmailId { get; set; }

    /// <summary>
    /// Comma-separated list of attachment file URLs (uploaded via /api/v1/email/upload-attachment).
    /// Null if no attachments.
    /// </summary>
    [MaxLength(4000)]
    public string? Attachments { get; set; }

    /// <summary>
    /// Sender role used to route the outbound From: address.
    /// </summary>
    public EmailSenderRole SenderRole { get; set; } = EmailSenderRole.Default;
}

/// <summary>
/// Email delivery status.
/// </summary>
public enum EmailDeliveryStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
    Cancelled = 3,
}

/// <summary>
/// Type of email recipient. The numeric values are persisted in sent email history.
/// </summary>
public enum RecipientType
{
    User = 0,
    CustomerAccount = 1,
    Custom = 2,
}
