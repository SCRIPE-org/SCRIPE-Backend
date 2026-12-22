using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Stores a WebAuthn/FIDO2 passkey credential registered by an admin.
/// Each admin can have multiple passkeys (e.g., Touch ID, YubiKey, Windows Hello).
/// Credentials are discoverable (resident) by default for passwordless flows.
/// </summary>
public class UserPasskey : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>Admin who owns this passkey</summary>
    public Guid AdminId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors owning <see cref="Admin.TenantId"/>; null for platform-level admins) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Credential ID from the authenticator (base64url encoded).
    /// Unique across all passkeys; used to look up the credential during authentication.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(1024)]
    public string CredentialId { get; set; } = null!;

    /// <summary>
    /// COSE public key from the authenticator (base64url encoded).
    /// Used to verify assertion signatures during authentication ceremonies.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(2048)]
    public string PublicKey { get; set; } = null!;

    /// <summary>
    /// Signature counter — incremented by the authenticator on each use.
    /// Used for clone detection: if the counter goes backwards, the credential may be cloned.
    /// </summary>
    public uint SignatureCounter { get; set; }

    /// <summary>
    /// AAGUID identifying the authenticator model (e.g., YubiKey 5, iCloud Keychain).
    /// May be all zeros for privacy-preserving authenticators.
    /// </summary>
    [MaxLength(36)]
    public string? Aaguid { get; set; }

    /// <summary>
    /// User-assigned friendly name for this passkey (e.g., "MacBook Touch ID", "YubiKey 5C NFC").
    /// Displayed in the passkey management list.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// Attestation type used during registration (none, indirect, direct, enterprise).
    /// "none" is the default privacy-preserving option.
    /// </summary>
    [MaxLength(64)]
    public string AttestationType { get; set; } = "none";

    /// <summary>
    /// Transport hints from the authenticator (comma-separated: usb, nfc, ble, internal, hybrid).
    /// Used to filter allowCredentials by available transports during authentication.
    /// </summary>
    [MaxLength(200)]
    public string? Transports { get; set; }

    /// <summary>When this passkey was last successfully used for authentication</summary>
    public DateTime? LastUsedAt { get; set; }

    /// <summary>
    /// Whether this is a discoverable/resident credential.
    /// Discoverable credentials enable true passwordless login (no username required).
    /// </summary>
    public bool IsDiscoverable { get; set; }

    /// <summary>WebAuthn attachment ceremony mode ("platform", "hybrid", or "cross-platform").</summary>
    [MaxLength(32)]
    public string? AttachmentMode { get; set; }

    /// <summary>WebAuthn credential backup eligibility classification ("SingleDevice" or "MultiDevice").</summary>
    [MaxLength(32)]
    public string? DeviceType { get; set; }

    /// <summary>Whether the authenticator reported that the credential is currently backed up.</summary>
    public bool IsBackedUp { get; set; }

    /// <summary>WebAuthn user handle bytes (<c>Fido2User.Id</c>) bound at credential creation.</summary>
    [MaxLength(256)]
    public byte[]? UserHandle { get; set; }

    /// <summary>Relying Party ID (<c>rp.id</c>) bound to this passkey at registration.</summary>
    [MaxLength(253)]
    public string? RpId { get; set; }

    /// <summary>Browser origin (<c>scheme://host[:port]</c>) captured during registration.</summary>
    [MaxLength(255)]
    public string? RegistrationOrigin { get; set; }

    // Navigation
    /// <summary>Navigation property to the administrator who owns this passkey.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = default!;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
