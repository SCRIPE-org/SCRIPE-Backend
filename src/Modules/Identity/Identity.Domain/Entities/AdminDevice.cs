using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:N Field hardware, pitch-side tablet, wearable telemetry bridge, and offline stadium dead-zone sync node.
/// </summary>
public class AdminDevice : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Friendly hardware name (e.g., Pitch-Side iPad Pro 13", Catapult Vector Receiver).</summary>
    [Required]
    [MaxLength(150)]
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>Hardware category (PitchTablet, WearableBridge, Workstation).</summary>
    [Required]
    [MaxLength(64)]
    public string DeviceCategory { get; set; } = "PitchTablet";

    /// <summary>Operating system or firmware version (e.g., iPadOS 18.2, Catapult OS 6.4).</summary>
    [MaxLength(100)]
    public string PlatformOs { get; set; } = "iPadOS 18.2";

    /// <summary>Cryptographic hardware fingerprint or serial identifier.</summary>
    [Required]
    [MaxLength(128)]
    public string HardwareFingerprint { get; set; } = string.Empty;

    /// <summary>Zero-Trust hardware security posture score (0 to 100).</summary>
    public int PostureScore { get; set; } = 96;

    /// <summary>Whether the device is currently approved for pitch-side and offline operations.</summary>
    public bool IsTrusted { get; set; } = true;

    /// <summary>UTC timestamp of the most recent Offline Stadium Dead-Zone Sync.</summary>
    public DateTime? LastOfflineSyncAtUtc { get; set; }

    /// <summary>JSON array of pre-cached encrypted offline packages (SquadRosters, MedicalCards, TacticalBoards).</summary>
    [MaxLength(2000)]
    public string OfflinePackagesJson { get; set; } = "[\"SquadRosters\",\"MedicalCards\",\"TacticalBoards\"]";
}
