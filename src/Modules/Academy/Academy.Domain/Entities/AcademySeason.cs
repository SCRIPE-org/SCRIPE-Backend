using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Academy.Domain.Enums;

namespace Academy.Domain.Entities;

/// <summary>
/// Operational term or season within an Academy tenant.
/// Governs the delivery window for program offerings.
/// </summary>
public sealed class AcademySeason : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SeasonStatus Status { get; set; } = SeasonStatus.Draft;
}
