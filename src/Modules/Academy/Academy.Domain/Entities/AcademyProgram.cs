using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Reusable academy training program curriculum.
/// Defines age eligibility, skill level, and sport taxonomy reference.
/// </summary>
public sealed class AcademyProgram : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Reference to canonical Sport owned by Sports Core module.
    /// </summary>
    public Guid SportId { get; set; }

    /// <summary>
    /// Optional reference to canonical Discipline owned by Sports Core module.
    /// </summary>
    public Guid? DisciplineId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }

    public int MinAge { get; set; }
    public int MaxAge { get; set; }
    public ProgramLevel Level { get; set; } = ProgramLevel.Beginner;
    public GenderCriteria GenderCriteria { get; set; } = GenderCriteria.Mixed;
    public ProgramStatus Status { get; set; } = ProgramStatus.Draft;
    public int Version { get; set; } = 1;
}
