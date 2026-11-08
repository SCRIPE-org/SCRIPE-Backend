using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Enterprise B2B security profile per Administrator.
/// Stores CIDR allowlist policy, 15-minute Biometric Sudo elevation context, and rotating Support Verification PIN.
/// </summary>
public class AdminSecurityProfile : AuditableEntity<Guid>
{
    public Guid AdminId { get; set; }
    public virtual Admin Admin { get; set; } = null!;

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
}
