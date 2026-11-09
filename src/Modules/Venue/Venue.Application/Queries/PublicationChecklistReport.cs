namespace Venue.Application.Queries;

/// <summary>One unmet Slice A publication prerequisite, with a stable code and a human message.</summary>
/// <summary>
/// Represents the PublicationBlocker type.
/// </summary>
public sealed record PublicationBlocker(string Code, string Message);

/// <summary>
/// Every unmet prerequisite for operational publication, evaluated all at once (not fail-fast)
/// so a caller can show the complete checklist rather than one error at a time. Modeled on the
/// existing Entitlements <c>DowngradeImpactReport</c> pattern (a report record returned from a
/// query, not a single-error <c>Result</c> failure).
/// </summary>
public sealed record PublicationChecklistReport(
    bool CanPublish,
    IReadOnlyList<PublicationBlocker> Blockers
);
