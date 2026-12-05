using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Sovereign trial application and technical evaluation lifecycle.
/// Enforces two-key principle:
/// 1. Head Coach or Coach evaluates technical performance (TechnicalRecommendation, RecommendedLevel, Notes)
/// 2. Academy Director or Admin accepts and converts into governed enrollment.
/// </summary>
public sealed class AcademyTrial : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid AthleteId { get; set; }
    public Guid OfferingId { get; set; }

    public DateOnly ScheduledDate { get; set; }
    public string? ScheduledTime { get; set; }

    public TrialStatus Status { get; set; } = TrialStatus.Requested;

    // Technical Evaluation (Coach realm)
    public Guid? EvaluatingCoachId { get; set; }
    public string? TechnicalRecommendation { get; set; }
    public ProgramLevel? RecommendedLevel { get; set; }
    public int? TechnicalScore { get; set; }
    public decimal? OverallScore { get; set; }

    [AuditRedacted]
    public string? RubricBreakdownJson { get; set; }

    [AuditRedacted]
    public string? TechnicalNotes { get; set; }
    public DateTimeOffset? EvaluatedAt { get; set; }

    // Administrative Governance (Admin/Director realm)
    [AuditRedacted]
    public string? AdminDecisionNotes { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
}
