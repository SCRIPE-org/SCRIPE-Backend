using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Recruitment candidate profile. Owned by HRMS, tenant-scoped.
/// References OrganizationCore branch/department by logical ID only (no cross-module FKs).
/// </summary>
public class Candidate : AuditableEntity<Guid>, ITenantAwareEntity, IConcurrencyAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Sequential per-tenant candidate code (e.g., CND-000001).
    /// </summary>
    public string CandidateCode { get; set; } = string.Empty;

    [AuditRedacted]
    public string FullName { get; set; } = string.Empty;

    [AuditRedacted]
    public string? Email { get; set; }

    [AuditRedacted]
    public string? Phone { get; set; }

    public Guid? JobDefinitionId { get; set; }

    public string? AppliedJobTitle { get; set; }

    public Guid? JobGradeId { get; set; }

    public Guid? IntendedBranchId { get; set; }

    public Guid? IntendedDepartmentId { get; set; }

    public DateTime ApplicationDate { get; set; } = DateTime.UtcNow.Date;

    public string? Source { get; set; }

    public CandidateStatus Status { get; set; } = CandidateStatus.New;

    public string? DecisionReason { get; set; }

    public Guid? ConvertedStaffMemberId { get; set; }

    public DateTime? ConvertedAt { get; set; }

    public Guid? ConvertedByUserId { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token (16-byte GUID array).
    /// </summary>
    public byte[]? RowVersion { get; set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();

    public virtual ICollection<CandidateInterview> Interviews { get; set; } =
        new List<CandidateInterview>();

    public virtual ICollection<CandidateDocument> Documents { get; set; } =
        new List<CandidateDocument>();

    public virtual ICollection<CandidateActivity> Activities { get; set; } =
        new List<CandidateActivity>();
}
