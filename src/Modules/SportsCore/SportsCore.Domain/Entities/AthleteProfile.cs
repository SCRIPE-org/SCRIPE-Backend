using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace SportsCore.Domain.Entities;

/// <summary>
/// Sovereign athlete profile entity owned by Sports Core.
/// References canonical Contact in Contacts, independent of any single module.
/// </summary>
public sealed class AthleteProfile : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Canonical Contact ID in Contacts.
    /// </summary>
    public Guid ContactId { get; set; }

    public ICollection<AthleteSportParticipation> Participations { get; set; } =
        new List<AthleteSportParticipation>();
}
