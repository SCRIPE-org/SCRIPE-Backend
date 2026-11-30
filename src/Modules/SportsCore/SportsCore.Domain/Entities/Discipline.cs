using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Sovereign discipline/sub-category within a Sport, owned strictly by Sports Core.
/// Example: Swimming -> Freestyle, Butterfly, Breaststroke.
/// Football -> 11-a-side, Futsal, Beach Soccer.
/// </summary>
public sealed class Discipline : AuditableEntity<Guid>
{
    public Guid SportId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
}
