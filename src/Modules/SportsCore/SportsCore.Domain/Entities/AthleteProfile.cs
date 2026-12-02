using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Sovereign athlete profile entity owned by Sports Core.
/// References canonical Party in PartyKernel, independent of any single module.
/// </summary>
public sealed class AthleteProfile : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Canonical Party ID in PartyKernel.
    /// </summary>
    public Guid PartyId { get; set; }

    public ICollection<AthleteSportParticipation> Participations { get; set; } =
        new List<AthleteSportParticipation>();
}
