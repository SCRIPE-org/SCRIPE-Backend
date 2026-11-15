namespace Venue.Domain.Entities;

/// <summary>
/// Operational publication status of a <see cref="SchedulableResource"/> — whether it is
/// visible/usable for operational scheduling. Deliberately distinct from commercial-booking
/// readiness (whether it can be publicly booked and paid for), which depends on CatalogPricing
/// (Slice C) and does not exist yet; see <c>SchedulableResource.CommercialReadinessNote</c>.
/// </summary>
public enum PublicationStatus
{
    /// <summary>Not yet published for operational scheduling.</summary>
    Draft = 0,

    /// <summary>Published and active for operational scheduling.</summary>
    Published = 1,
}
