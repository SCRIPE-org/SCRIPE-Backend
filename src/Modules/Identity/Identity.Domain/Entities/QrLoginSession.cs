using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Represents a QR-based cross-device login session.
///
/// Flow:
///   1. Desktop browser creates a session (Pending) → QR code displayed
///   2. User scans QR with authenticated mobile device → status = Scanned
///   3. User approves on mobile → status = Approved (no token stored at rest)
///   4. Desktop browser polls once → atomic Approved → Consumed, tokens minted on collection
///
/// Sessions are short-lived (5 minutes) and single-use.
/// Expired sessions are cleaned up by AuthSessionCleanupJob.
/// </summary>
public class QrLoginSession : AuditableEntity<Guid>
{
    /// <summary>
    /// Unique session token embedded in the QR code.
    /// Cryptographically random (64 bytes, base64url encoded).
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string SessionToken { get; set; } = null!;

    /// <summary>Current status of the QR login session</summary>
    public QrSessionStatus Status { get; set; } = QrSessionStatus.Pending;

    /// <summary>IP address of the device that initiated the QR request (desktop browser)</summary>
    [AuditRedacted]
    [MaxLength(50)]
    public string? InitiatorIp { get; set; }

    /// <summary>Maximum allowed length for the initiating browser User-Agent string.</summary>
    public const int MaxInitiatorUserAgentLength = 500;

    private string? _initiatorUserAgent;

    /// <summary>User-Agent of the initiating browser (shown to approver for verification).</summary>
    [AuditRedacted]
    [MaxLength(MaxInitiatorUserAgentLength)]
    public string? InitiatorUserAgent
    {
        get => _initiatorUserAgent;
        // User-Agent is plain text used to help the approver recognize the requesting device.
        set =>
            _initiatorUserAgent = value is { Length: > MaxInitiatorUserAgentLength }
                ? value[..MaxInitiatorUserAgentLength]
                : value;
    }

    /// <summary>Admin who approved the session from their authenticated device</summary>
    public Guid? ApprovedByAdminId { get; set; }

    /// <summary>Timestamp when the session was approved</summary>
    public DateTime? ApprovedAt { get; set; }

    /// <summary>
    /// JWT access token generated for the initiating device after approval.
    /// Set during approval, consumed once by the polling endpoint.
    /// </summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? AccessToken { get; set; }

    /// <summary>
    /// Refresh token value for the initiating device session.
    /// Set during approval, consumed once by the polling endpoint.
    /// </summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? RefreshTokenValue { get; set; }

    /// <summary>Token expiry timestamp (for the issued JWT)</summary>
    public DateTime? TokenExpiresAt { get; set; }

    /// <summary>Session expiry — 5 minutes from creation</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Optional: tenant scope for the login session</summary>
    public Guid? TenantId { get; set; }

    // Navigation
    /// <summary>Navigation property to the administrator who approved this QR login session.</summary>
    public virtual global::Identity.Domain.Entities.User? ApprovedByAdmin { get; set; }
}
