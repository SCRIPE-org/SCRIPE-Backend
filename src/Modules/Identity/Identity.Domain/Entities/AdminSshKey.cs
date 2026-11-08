using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:N Data-Science SSH or GPG public key registered by an administrator for signed tactical notebooks and exports.
/// </summary>
public class AdminSshKey : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Friendly label for the SSH/GPG key (e.g., MacBook M4 Max — Tactical Notebook Key).</summary>
    [Required]
    [MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Cryptographic algorithm type (ssh-ed25519, ssh-rsa, gpg).</summary>
    [Required]
    [MaxLength(32)]
    public string KeyType { get; set; } = "ssh-ed25519";

    /// <summary>Public key material in OpenSSH or ASCII-armored PGP format.</summary>
    [Required]
    [MaxLength(4000)]
    public string PublicKeyMaterial { get; set; } = string.Empty;

    /// <summary>SHA-256 fingerprint of the public key (e.g., SHA256:9f8a...).</summary>
    [Required]
    [MaxLength(128)]
    public string FingerprintSha256 { get; set; } = string.Empty;

    /// <summary>UTC timestamp when this key was last used to verify a signature.</summary>
    public DateTime? LastUsedAtUtc { get; set; }
}
