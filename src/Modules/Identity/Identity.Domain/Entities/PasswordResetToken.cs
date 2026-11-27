using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Persists a hashed single-use credential for email-based password recovery: either a
/// short-lived magic-link reset token (<see cref="PurposeMagicLink"/>) or a single-use
/// reset grant issued after OTP/token verification (<see cref="PurposeResetGrant"/>).
/// Stored without a global tenant filter so pre-authentication multi-workspace recovery
/// can query and consume tokens atomically across tenants.
/// </summary>
public class PasswordResetToken : AuditableEntity<Guid>
{
    /// <summary>Token purpose value for email magic-link password reset tokens.</summary>
    public const string PurposeMagicLink = "magic-link";

    /// <summary>Token purpose value for short-lived reset grant tokens returned by verification.</summary>
    public const string PurposeResetGrant = "reset-grant";

    /// <summary>Maximum verification attempts permitted before a token is rejected.</summary>
    public const int MaxVerificationAttempts = 5;

    /// <summary>Lowercase trimmed email address bound to this recovery credential.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(256)]
    public string NormalizedEmail { get; set; } = string.Empty;

    /// <summary>Lowercase SHA-256 hex digest of the raw recovery or reset-grant token.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(64)]
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>Credential purpose (<see cref="PurposeMagicLink"/> or <see cref="PurposeResetGrant"/>).</summary>
    [Required]
    [MaxLength(32)]
    public string Purpose { get; set; } = PurposeMagicLink;

    /// <summary>Optional specific tenant identifier for single-tenant or user-portal resets.</summary>
    public Guid? ScopedTenantId { get; set; }

    /// <summary>JSON array of allowed tenant identifiers authorized by this credential.</summary>
    [Required]
    [MaxLength(4000)]
    public string AllowedTenantIdsJson { get; set; } = "[]";

    /// <summary>Identifier of the originating OTP or magic-link credential for reset grants.</summary>
    public Guid? SourceCredentialId { get; set; }

    /// <summary>Specific target administrator identifier when initiated by an administrator.</summary>
    public Guid? TargetAdminId { get; set; }

    /// <summary>Administrator identifier that requested this reset link when admin-initiated.</summary>
    public Guid? InitiatedByAdminId { get; set; }

    /// <summary>UTC timestamp after which the credential can no longer be verified or consumed.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Number of failed verification attempts recorded against this token.</summary>
    public int FailedAttempts { get; set; }

    /// <summary>Whether the credential has already been atomically consumed.</summary>
    public bool IsConsumed { get; set; }

    /// <summary>UTC timestamp when the credential was consumed, if applicable.</summary>
    public DateTime? ConsumedAt { get; set; }

    /// <summary>Returns true when the credential has not expired, failed out, or been consumed.</summary>
    public bool IsCurrentlyValid(DateTime utcNow) =>
        !IsConsumed
        && ExpiresAt > utcNow
        && FailedAttempts < MaxVerificationAttempts;
}
