namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// Operational publication status of a <see cref="SchedulableResource"/> — whether it is
/// visible/usable for operational scheduling. Deliberately distinct from commercial-booking
/// readiness (whether it can be publicly booked and paid for), which depends on CatalogPricing
/// (Slice C) and does not exist yet; see <c>SchedulableResource.CommercialReadinessNote</c>.
/// </summary>
public enum PublicationStatus
{
    Draft = 0,
    Published = 1,
}
