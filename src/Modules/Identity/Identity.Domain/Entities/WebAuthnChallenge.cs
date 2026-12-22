using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Short-lived challenge entity for WebAuthn registration and authentication ceremonies.
/// Challenges are bound to a specific origin and ceremony type, with a 5-minute TTL.
/// Single-use: marked as used after verification to prevent replay attacks.
/// </summary>
public class WebAuthnChallenge : AuditableEntity<Guid>
{
    /// <summary>
    /// Cryptographically random challenge bytes (base64url encoded).
    /// Generated server-side and sent to the authenticator via the browser.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string Challenge { get; set; } = null!;

    /// <summary>
    /// Admin ID for the ceremony. Null during discoverable authentication
    /// (where the admin is identified by the credential's userHandle).
    /// </summary>
    public Guid? AdminId { get; set; }

    /// <summary>
    /// Type of WebAuthn ceremony: "registration" or "authentication".
    /// Used to match the correct challenge during verification.
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string CeremonyType { get; set; } = null!;

    /// <summary>Expiry timestamp — 5 minutes from creation</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Whether this challenge has been consumed by a ceremony completion</summary>
    public bool IsUsed { get; set; }

    /// <summary>
    /// The origin (scheme + host) that initiated the ceremony.
    /// Verified during completion to prevent cross-origin attacks.
    /// </summary>
    [MaxLength(200)]
    public string? Origin { get; set; }

    /// <summary>Relying Party ID (<c>rp.id</c>) bound to this WebAuthn ceremony.</summary>
    [MaxLength(253)]
    public string? RpId { get; set; }

    /// <summary>Opaque token correlating client completion requests to the server-side challenge state.</summary>
    [AuditRedacted]
    [MaxLength(128)]
    public string? ChallengeToken { get; set; }

    /// <summary>Serialized Fido2NetLib CredentialCreateOptions or AssertionOptions JSON.</summary>
    [AuditRedacted]
    [MaxLength(50000)]
    public string? OptionsJson { get; set; }

    // Navigation
    /// <summary>Navigation property to the administrator associated with this ceremony, if known.</summary>
    public virtual global::Identity.Domain.Entities.User? Admin { get; set; }
}
