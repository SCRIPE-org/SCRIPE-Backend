using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:N Sports coaching license, medical accreditation, or SafeSport/DBS child-safeguarding clearance record.
/// </summary>
public class AdminCredential : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Credential category (CoachingLicense, SafeSport, Medical).</summary>
    [Required]
    [MaxLength(64)]
    public string Category { get; set; } = "CoachingLicense";

    /// <summary>Issuing federation or authority (UEFA, CAF, FIFA, SafeSport, DBS).</summary>
    [Required]
    [MaxLength(100)]
    public string IssuingBody { get; set; } = "UEFA";

    /// <summary>Official title of the license or clearance (e.g., UEFA Pro License).</summary>
    [Required]
    [MaxLength(200)]
    public string CredentialTitle { get; set; } = string.Empty;

    /// <summary>Official certificate or registration reference number.</summary>
    [Required]
    [MaxLength(100)]
    public string CertificateNumber { get; set; } = string.Empty;

    /// <summary>UTC date when the credential was issued.</summary>
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>UTC expiration date for automated 90/60/30-day renewal alerts.</summary>
    public DateTime? ExpiresAtUtc { get; set; }

    /// <summary>Verification lifecycle status (Verified, Pending, Expiring, Expired).</summary>
    [Required]
    [MaxLength(32)]
    public string VerificationStatus { get; set; } = "Verified";

    /// <summary>Optional document or PDF attachment URL.</summary>
    [MaxLength(500)]
    public string? AttachmentUrl { get; set; }

    /// <summary>JSON array of cleared stadium zones (Pitch-Side, Medical Room, Tactical Box, VIP).</summary>
    [MaxLength(500)]
    public string StadiumZonesJson { get; set; } = "[\"Pitch-Side\",\"Tactical Box\"]";
}
