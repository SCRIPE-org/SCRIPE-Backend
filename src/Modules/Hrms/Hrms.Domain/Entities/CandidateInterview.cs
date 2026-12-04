using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Scheduled, rescheduled, completed, or cancelled interview round for a candidate.
/// </summary>
public class CandidateInterview : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid CandidateId { get; set; }

    public virtual Candidate Candidate { get; set; } = null!;

    public int RoundNumber { get; set; }

    public InterviewType InterviewType { get; set; } = InterviewType.HR;

    public DateTime ScheduledStartUtc { get; set; }

    public DateTime ScheduledEndUtc { get; set; }

    public Guid? InterviewerStaffMemberId { get; set; }

    public string InterviewerName { get; set; } = string.Empty;

    public string? LocationOrLink { get; set; }

    public InterviewStatus Status { get; set; } = InterviewStatus.Scheduled;

    public int? Score { get; set; }

    public InterviewRecommendation Recommendation { get; set; } = InterviewRecommendation.Pending;

    public string? EvaluationSummary { get; set; }

    public DateTime? RescheduledFromUtc { get; set; }

    public string? RescheduleReason { get; set; }

    public string? CancellationReason { get; set; }
}
