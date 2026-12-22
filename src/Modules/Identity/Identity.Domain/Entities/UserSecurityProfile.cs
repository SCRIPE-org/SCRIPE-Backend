using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Enterprise B2B security profile per Administrator.
/// Stores CIDR allowlist policy, 15-minute Biometric Sudo elevation context, and rotating Support Verification PIN.
/// </summary>
public class UserSecurityProfile : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>The administrator associated with this security profile.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual global::Identity.Domain.Entities.User Admin { get; set; } = null!;

    /// <summary>Optional tenant scope for tenant-level security overrides.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>JSON array of allowed CIDR blocks for IP restriction.</summary>
    [MaxLength(2000)]
    public string? AllowedCidrsJson { get; set; }

    /// <summary>Rotating 6-digit support verification PIN for enterprise support escalations.</summary>
    [AuditRedacted]
    [MaxLength(16)]
    public string? SupportVerificationPin { get; set; }

    /// <summary>Expiry UTC timestamp for the current Support Verification PIN.</summary>
    public DateTime? SupportPinExpiresAtUtc { get; set; }

    /// <summary>Designated succession custodian admin ID when this account is deactivated.</summary>
    public Guid? SuccessionCustodianAdminId { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
