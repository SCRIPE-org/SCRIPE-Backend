namespace ResourceSchedulingBooking.Domain.Availability;

/// <summary>
/// The outcome of <see cref="AvailabilityPrecedenceResolver.Resolve"/>: the final open/closed
/// answer, which layer decided it, an operator-facing reason where one exists, and whether a hard
/// block was encountered and/or bypassed by a privileged override.
/// </summary>
/// <param name="HardBlockEncountered">
/// True whenever a <c>HardBlock</c> Blackout or MaintenanceBlock overlapped the requested
/// interval, regardless of whether <c>privilegedOverride</c> bypassed it. A caller that must
/// reject an action unless a hard block is absent (e.g. creating an opening exception) should test
/// this flag, not <see cref="Decision"/> alone — <see cref="Decision"/> can also read
/// <see cref="AvailabilityDecision.Closed"/> because of an ordinary *soft* block, which is not the
/// same situation.
/// </param>
/// <param name="HardBlockOverridden">True when a hard block was encountered AND bypassed via <c>privilegedOverride</c>.</param>
public readonly record struct AvailabilityResolution(
    AvailabilityDecision Decision,
    AvailabilitySourceLayer DecidingLayer,
    string? Reason,
    bool HardBlockEncountered,
    bool HardBlockOverridden);
