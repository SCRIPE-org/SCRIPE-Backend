using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:1 Zero-Trust security profile for an administrator.
/// Stores cryptographic hashes for Duress/Panic PIN, Digital Approval Seal, Travel Shield state,
/// CIDR geo-fencing rules, AES-256-GCM personal vault ciphertext, CalDAV feed token hash, and rotating Support PIN.
/// </summary>
public class AdminSecurityProfile : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier (1:1).</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>SHA-256 hash of the secondary Duress / Panic PIN.</summary>
    [AuditRedacted]
    [MaxLength(128)]
    public string? DuressPinHash { get; set; }

    /// <summary>Whether Zero-Trust Away-Match Travel Shield is currently active.</summary>
    public bool TravelShieldEnabled { get; set; }

    /// <summary>UTC expiration timestamp when Travel Shield automatically deactivates.</summary>
    public DateTime? TravelShieldExpiresAtUtc { get; set; }

    /// <summary>JSON array of trusted stadium/HQ CIDR subnets (e.g. ["196.219.0.0/16", "10.20.0.0/24"]).</summary>
    [MaxLength(2000)]
    public string AllowedCidrsJson { get; set; } = "[]";

    /// <summary>Public key PEM for verifying cryptographic document approvals.</summary>
    [MaxLength(4000)]
    public string? SigningKeyPublicPem { get; set; }

    /// <summary>SHA-256 hash of the 6-digit cryptographic signing PIN.</summary>
    [AuditRedacted]
    [MaxLength(128)]
    public string? SigningPinHash { get; set; }

    /// <summary>SVG or vector signature representation for official club documents.</summary>
    [MaxLength(8000)]
    public string? DigitalSealSvg { get; set; }

    /// <summary>Client-side AES-256-GCM encrypted zero-knowledge executive scratchpad ciphertext.</summary>
    [AuditRedacted]
    [MaxLength(8000)]
    public string? EncryptedVaultCiphertext { get; set; }

    /// <summary>SHA-256 hash of the revocable iCal/CalDAV pitch schedule feed token.</summary>
    [AuditRedacted]
    [MaxLength(128)]
    public string? CalDavFeedTokenHash { get; set; }

    /// <summary>Rotating 6-digit support verification PIN for 24/7 SLA concierge verification.</summary>
    [AuditRedacted]
    [MaxLength(16)]
    public string? SupportVerificationPin { get; set; }

    /// <summary>UTC expiration timestamp for the rotating support verification PIN.</summary>
    public DateTime? SupportPinExpiresAtUtc { get; set; }

    /// <summary>Succession custodian administrator ID for offboarding/leave asset handoff.</summary>
    public Guid? SuccessionCustodianAdminId { get; set; }

    /// <summary>Whether anonymized AI tactical model telemetry benchmarking is permitted.</summary>
    public bool AiTelemetryConsentEnabled { get; set; } = true;
}
