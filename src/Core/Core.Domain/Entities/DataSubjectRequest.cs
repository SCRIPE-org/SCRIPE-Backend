using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Data Subject Request — tracks GDPR Article 17 (erasure), Article 20 (portability),
/// and Article 16 (rectification) workflows.
///
/// Flow: Request → Verify identity → Scan modules for PII → Admin review → Execute → Confirm
///
/// The request itself is ALWAYS retained in the audit trail (GDPR allows this for legal basis).
/// </summary>
public class DataSubjectRequest : AuditableEntity<Guid>
{
    /// <summary>
    /// Tenant context for this request.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Type of DSR (erasure, access, rectification).
    /// </summary>
    public DsrType Type { get; set; }

    /// <summary>
    /// Current status in the workflow pipeline.
    /// </summary>
    public DsrStatus Status { get; set; } = DsrStatus.Pending;

    /// <summary>
    /// Email of the data subject requesting the action.
    /// Used for identity verification and sending confirmation.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string SubjectEmail { get; set; } = string.Empty;

    /// <summary>
    /// Full name of the data subject (for tracking).
    /// </summary>
    [MaxLength(200)]
    public string? SubjectName { get; set; }

    /// <summary>
    /// User ID of the data subject (if known / matched after verification).
    /// </summary>
    public Guid? SubjectUserId { get; set; }

    /// <summary>
    /// Admin ID of the data subject (if the subject is an admin).
    /// </summary>
    public Guid? SubjectAdminId { get; set; }

    /// <summary>
    /// Identity verification token (sent via email for confirmation).
    /// </summary>
    [MaxLength(200)]
    public string? VerificationToken { get; set; }

    /// <summary>
    /// When the identity was verified.
    /// </summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>
    /// JSON report of PII found across all modules during the scan phase.
    /// Format: { "Identity": ["Email", "PhoneNumber"], "Entitlements": ["BillingEmail"] }
    /// </summary>
    public string? ScanResultJson { get; set; }

    /// <summary>
    /// Admin who reviewed and approved/rejected the request.
    /// </summary>
    public Guid? ReviewedBy { get; set; }

    /// <summary>
    /// When the request was reviewed.
    /// </summary>
    public DateTime? ReviewedAt { get; set; }

    /// <summary>
    /// Reason for approval or rejection (required for audit trail).
    /// </summary>
    [MaxLength(1000)]
    public string? ReviewNotes { get; set; }

    /// <summary>
    /// When the execution (anonymization/deletion) completed.
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// JSON log of all actions taken during execution.
    /// Format: [{ "Module": "Identity", "Action": "Anonymized", "Fields": ["Email","Phone"], "Count": 1 }]
    /// </summary>
    public string? ExecutionLogJson { get; set; }

    /// <summary>
    /// IP address of the requester (recorded at submission time for legal compliance).
    /// </summary>
    [MaxLength(50)]
    public string? RequesterIpAddress { get; set; }
}
