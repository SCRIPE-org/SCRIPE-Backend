using System.ComponentModel.DataAnnotations;
using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// A Data Subject Request (DSR) ticket.
/// Tracks the full lifecycle of a data subject's request for Export, Erasure, Rectification, or Restriction.
/// </summary>
public class DataSubjectRequest : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }

    public SubjectType SubjectType { get; set; }

    /// <summary>ID of the Admin or User — NOT a FK (cross-module reference).</summary>
    public Guid SubjectId { get; set; }

    /// <summary>Email of the subject at request time (denormalized for display after anonymization).</summary>
    [MaxLength(500)]
    public string SubjectEmail { get; set; } = null!;

    public DsrRequestType RequestType { get; set; }

    public Guid RegulationProfileId { get; set; }

    public DsrStatus Status { get; set; } = DsrStatus.Pending;

    /// <summary>SLA deadline: CreatedAt + RegulationProfile.DsrDeadlineDays. Auto-calculated.</summary>
    public DateTime Deadline { get; set; }

    /// <summary>Admin who is handling this DSR (auto-assigned or manually assigned).</summary>
    public Guid? AssignedToAdminId { get; set; }

    /// <summary>Reason for approval or rejection.</summary>
    [MaxLength(2000)]
    public string? Resolution { get; set; }

    /// <summary>
    /// Signed URL to download the export file.
    /// AES-encrypted. Valid for 24 hours. Nulled after DsrExportCleanupJob runs.
    /// </summary>
    [MaxLength(2000)]
    public string? ExportFileUrl { get; set; }

    /// <summary>UTC time when export file was generated.</summary>
    public DateTime? ExportGeneratedAt { get; set; }

    /// <summary>
    /// The assembled per-module export payload, JSON-serialized. Populated by
    /// DsrExecutionJob when all IUserDataProvider modules report success; served
    /// by the download endpoint. Nulled (alongside ExportFileUrl) by
    /// DsrExportCleanupJob once the retention window elapses.
    /// </summary>
    public string? ExportDataJson { get; set; }

    /// <summary>UTC time when the DSR was completed (all modules processed).</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Whether the erasure nuclear action gate has been confirmed by the admin.</summary>
    public bool ErasureConfirmed { get; set; }

    /// <summary>
    /// Adaptive grace period end time for erasure DSRs.
    /// Erasure execution is deferred until this time (24h default, min 2h near SLA).
    /// </summary>
    public DateTime? ErasureExecuteAfter { get; set; }

    /// <summary>Notes or additional context provided by the requester.</summary>
    [MaxLength(2000)]
    public string? RequesterNotes { get; set; }

    // Navigation
    public virtual RegulationProfile RegulationProfile { get; set; } = null!;
    public virtual ICollection<DsrStatusHistory> StatusHistory { get; set; } = [];
    public virtual ICollection<DsrModuleExecution> ModuleExecutions { get; set; } = [];
}
