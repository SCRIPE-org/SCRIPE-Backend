using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Sovereign sport classification owned strictly by Sports Core.
/// Acts as the single source of truth for sports taxonomy across all SCRIPE products.
/// </summary>
public sealed class Sport : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
}
