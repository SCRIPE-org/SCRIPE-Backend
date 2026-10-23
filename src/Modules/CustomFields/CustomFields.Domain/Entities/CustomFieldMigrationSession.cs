using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Tracks live database ciphertext rewrap migration sessions across key rotations.
/// Provides cursor batching state, progress metrics, and audit receipts.
/// </summary>
public class CustomFieldMigrationSession : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Tenant boundary identifier (null for global platform-wide rewrap).</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Tenant code slug ("__platform__" for platform-wide rewrap).</summary>
    public string TenantCode { get; set; } = string.Empty;

    /// <summary>Source platform key ID being migrated from.</summary>
    public int FromPlatformKeyId { get; set; }

    /// <summary>Target platform key ID being migrated to.</summary>
    public int ToPlatformKeyId { get; set; }

    /// <summary>Source tenant key version being migrated from.</summary>
    public int FromTenantVersion { get; set; }

    /// <summary>Target tenant key version being migrated to.</summary>
    public int ToTenantVersion { get; set; }

    /// <summary>Total sensitive records identified for migration at session start.</summary>
    public int TotalRecords { get; set; }

    /// <summary>Number of records successfully re-wrapped and committed.</summary>
    public int ProcessedRecords { get; set; }

    /// <summary>Number of records that failed re-wrapping due to corruption or tag mismatch.</summary>
    public int FailedRecords { get; set; }

    /// <summary>Current lifecycle status of the migration session.</summary>
    public MigrationSessionStatus Status { get; set; } = MigrationSessionStatus.Pending;

    /// <summary>Timestamp when batch processing began.</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>Timestamp when migration finalized (completed, failed, or cancelled).</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Diagnostic error message if the migration session failed.</summary>
    [AuditRedacted]
    public string? ErrorMessage { get; set; }

    /// <summary>Concurrency control token for optimistic locking.</summary>
    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
}
