using System.ComponentModel.DataAnnotations;

namespace Compliance.Domain.Entities;

/// <summary>
/// Generated compliance report snapshot (PDF).
/// Created on-demand or by scheduled report jobs.
/// </summary>
public class ComplianceReport : AuditableEntity<Guid>
{
    /// <summary>
    /// Null means a platform-level/global report, covering every tenant (e.g. "DSR handling
    /// across every tenant this quarter") -- a genuine compliance-officer scenario, not
    /// tenant-scoped like most entities. Visible to every tenant via the tenant filter's null
    /// disjunct (see BaseDbContext.ApplyTenantFilters). Only reachable as a real record via a
    /// genuine platform-level caller (see GenerateComplianceReportCommandHandler).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>Report type: "ComplianceSummary", "ConsentAudit", "DsrLog", "RetentionStatus".</summary>
    [Required, MaxLength(100)]
    public string ReportType { get; set; } = null!;

    [MaxLength(500)]
    public string? Title { get; set; }

    /// <summary>Regulation this report covers.</summary>
    public Guid? RegulationProfileId { get; set; }

    /// <summary>Start of the reporting period.</summary>
    public DateTime? PeriodStart { get; set; }

    /// <summary>End of the reporting period.</summary>
    public DateTime? PeriodEnd { get; set; }

    /// <summary>Download URL for the generated PDF. Auto-purged after 7 days.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(2000)]
    public string? FileUrl { get; set; }

    public long? FileSizeBytes { get; set; }

    public bool IsReady { get; set; }

    public DateTime? GeneratedAt { get; set; }

    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    // Navigation
    public virtual RegulationProfile? RegulationProfile { get; set; }
}
