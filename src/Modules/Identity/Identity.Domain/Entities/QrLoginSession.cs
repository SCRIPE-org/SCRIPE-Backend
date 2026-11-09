using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Represents a QR-based cross-device login session.
///
/// Flow:
///   1. Desktop browser creates a session (Pending) → QR code displayed
///   2. User scans QR with authenticated mobile device → status = Scanned
///   3. User approves on mobile → status = Approved, JWT + refresh token stored
///   4. Desktop browser polls and receives tokens → status = Consumed
///
/// Sessions are short-lived (5 minutes) and single-use.
/// Expired sessions are cleaned up by QrSessionCleanupJob.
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

    /// <summary>User-Agent of the initiating browser (shown to approver for verification)</summary>
    public const int MaxInitiatorUserAgentLength = 500;

    private string? _initiatorUserAgent;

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
    public virtual Admin? ApprovedByAdmin { get; set; }
}

/// <summary>
/// Status progression for QR login sessions.
/// Flow: Pending → Scanned → Approved → Consumed (success)
///       Pending → Expired (timeout)
///       Scanned → Rejected (user denied)
/// </summary>
public enum QrSessionStatus
{
    /// <summary>QR code displayed on desktop, waiting for mobile scan</summary>
    Pending = 0,

    /// <summary>QR scanned on mobile, showing confirmation prompt</summary>
    Scanned = 1,

    /// <summary>User approved on mobile — tokens ready for desktop</summary>
    Approved = 2,

    /// <summary>User explicitly rejected the sign-in request</summary>
    Rejected = 3,

    /// <summary>Session TTL exceeded (5 minutes)</summary>
    Expired = 4,

    /// <summary>Tokens successfully delivered to desktop browser (terminal state)</summary>
    Consumed = 5,
}
