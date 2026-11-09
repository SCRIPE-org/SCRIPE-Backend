using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// The base-truth layer of Architecture Map §7's availability precedence chain
/// (calendar → dated exception → blackout → maintenance) for one <see cref="SchedulableResource"/>.
/// Effective-dated so a resource's weekly pattern can change over time without losing history —
/// only one calendar may be <see cref="AvailabilityCalendarStatus.Active"/> for a given resource
/// over any overlapping effective range (enforced in <c>DefineAvailabilityCommandHandler</c>, not
/// by a database constraint, since "overlapping" spans an open-ended <see cref="EffectiveTo"/>).
/// </summary>
public class AvailabilityCalendar : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the resource this calendar governs (ordinary FK, no navigation back).</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Validated IANA timezone id the weekly windows' local times are expressed in.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>UTC date this calendar becomes effective (time-of-day component ignored).</summary>
    public DateTime EffectiveFrom { get; set; }

    /// <summary>UTC date this calendar stops being effective. Null means open-ended.</summary>
    public DateTime? EffectiveTo { get; set; }

    public AvailabilityCalendarStatus Status { get; set; } = AvailabilityCalendarStatus.Draft;

    /// <summary>
    /// Provider-neutral optimistic concurrency token. Replacement advances this value with a
    /// guarded UPDATE inside the same transaction that replaces the child windows.
    /// </summary>
    public long Version { get; set; } = 1;

    public virtual ICollection<AvailabilityWindow> Windows { get; set; } =
        new List<AvailabilityWindow>();

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
