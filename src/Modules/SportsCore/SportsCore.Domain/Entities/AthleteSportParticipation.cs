using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Specific sporting participation record for an athlete.
/// Enables multi-sport participation tracking (e.g. Football on Tuesdays, Swimming on Thursdays).
/// </summary>
public sealed class AthleteSportParticipation : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid AthleteProfileId { get; set; }
    public Guid SportId { get; set; }
    public Guid? DisciplineId { get; set; }

    public string SkillLevel { get; set; } = "Beginner";
    public DateOnly JoinedDate { get; set; }

    // Navigation
    public AthleteProfile? AthleteProfile { get; set; }
    public Sport? Sport { get; set; }
    public Discipline? Discipline { get; set; }
}
