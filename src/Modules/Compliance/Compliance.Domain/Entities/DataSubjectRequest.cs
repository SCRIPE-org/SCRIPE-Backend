using System.ComponentModel.DataAnnotations;
using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// A Data Subject Request (DSR) ticket.
/// Tracks the full lifecycle of a data subject's request for Export, Erasure, Rectification, or Restriction.
/// </summary>
public class DataSubjectRequest : AuditableEntity<Guid>
{
    /// <summary>
    /// Null means a platform-level/global DSR, spanning every tenant the data subject has
    /// interacted with (e.g. "export all my data across every tenant I've used") -- a genuine
    /// GDPR Art. 15/17 scenario, not tenant-scoped like most entities. Visible to every tenant
    /// via the tenant filter's null disjunct (see BaseDbContext.ApplyTenantFilters). Only
    /// reachable as a real record via a genuine platform-level caller (see
    /// SubmitDsrCommandHandler); the actual export/erasure execution (DsrExecutionJob) already
    /// operates purely by SubjectId/SubjectType across all tenants regardless of this field --
    /// TenantId here is a workflow/ownership attribute (which admin queue/quota this ticket
    /// belongs to), not a data-scoping parameter for the DSR's own execution.
    /// </summary>
    public Guid? TenantId { get; set; }

    public SubjectType SubjectType { get; set; }

    /// <summary>ID of the User or CustomerAccount — NOT a FK (cross-module reference).</summary>
    public Guid SubjectId { get; set; }

    /// <summary>Email of the subject at request time (denormalized for display after anonymization).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(500)]
    public string SubjectEmail { get; set; } = null!;

    public DsrRequestType RequestType { get; set; }

    public Guid RegulationProfileId { get; set; }

    public DsrStatus Status { get; set; } = DsrStatus.Pending;

    /// <summary>SLA deadline: CreatedAt + RegulationProfile.DsrDeadlineDays. Auto-calculated.</summary>
    public DateTime Deadline { get; set; }

    /// <summary>Operational user who is handling this DSR (auto-assigned or manually assigned).</summary>
    public Guid? AssignedToUserId { get; set; }

    /// <summary>Reason for approval or rejection.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? Resolution { get; set; }

    /// <summary>
    /// Signed URL to download the export file.
    /// AES-encrypted. Valid for 24 hours. Nulled after DsrExportCleanupJob runs.
    /// </summary>
    [Core.Domain.Abstractions.AuditRedacted]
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
    [Core.Domain.Abstractions.AuditRedacted]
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
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? RequesterNotes { get; set; }

    // Navigation
    public virtual RegulationProfile RegulationProfile { get; set; } = null!;
    public virtual ICollection<DsrStatusHistory> StatusHistory { get; set; } = [];
    public virtual ICollection<DsrModuleExecution> ModuleExecutions { get; set; } = [];
}
