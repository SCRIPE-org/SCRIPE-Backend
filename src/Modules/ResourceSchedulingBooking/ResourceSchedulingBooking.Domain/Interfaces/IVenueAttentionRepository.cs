using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

/// <summary>Truthful, read-only categories computed from RSB-owned operational facts.</summary>
public enum VenueAttentionSignalKind
{
    PublishedResourceWithoutUsableBaseCalendar = 1,
    HardBlackoutOverlapsLiveAllocation = 2,
    HardMaintenanceBlockOverlapsLiveAllocation = 3,
}

/// <summary>Operational urgency only; this is not the delivery-audit P0–P3 classification.</summary>
public enum VenueAttentionSeverity
{
    Warning = 1,
    High = 2,
}

/// <summary>Opaque application mapping is applied later; this repository returns only RSB facts.</summary>
public sealed record VenueAttentionSignalProjection(
    VenueAttentionSignalKind Kind,
    VenueAttentionSeverity Severity,
    Guid ResourceId,
    string ResourceName,
    Guid? ReservationId,
    Guid? BlockId,
    DateTime? StartUtc,
    DateTime? EndUtc,
    DateTime OccurredAtUtc);

public sealed record VenueAttentionSignalPage(
    IReadOnlyList<VenueAttentionSignalProjection> Items,
    int TotalCount);

/// <summary>
/// RSB-only attention read projection. Its caller supplies resource-profile ids already allowed
/// by the Identity-owned operational-scope decision, before count/order/page are evaluated.
/// </summary>
public interface IVenueAttentionRepository
{
    Task<VenueAttentionSignalPage> GetPagedAsync(
        IReadOnlyCollection<Guid> accessibleFacilityResourceProfileIds,
        IReadOnlyCollection<VenueAttentionSignalKind> allowedKinds,
        DateTime asOfUtc,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
