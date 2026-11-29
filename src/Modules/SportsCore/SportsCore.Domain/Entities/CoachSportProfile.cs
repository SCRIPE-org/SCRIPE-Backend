using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Coach sport qualification record owned by Sports Core.
/// Validates coach sport suitability and certification level without coupling to HRMS internals.
/// </summary>
public sealed class CoachSportProfile : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Staff member identifier (referenced from HRMS via IStaffReader).
    /// </summary>
    public Guid StaffMemberId { get; set; }

    public Guid SportId { get; set; }
    public Sport? Sport { get; set; }

    public Guid? DisciplineId { get; set; }
    public Discipline? Discipline { get; set; }

    public string? QualificationLevel { get; set; }

    [AuditRedacted]
    public string? LicenseNumber { get; set; }

    public DateOnly? LicenseExpiryDate { get; set; }
}
