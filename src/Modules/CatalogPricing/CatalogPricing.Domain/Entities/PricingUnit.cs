namespace CatalogPricing.Domain.Entities;

/// <summary>
/// The billable unit convention an <see cref="Offering"/> is priced by. Consumed by a future
/// Application-layer handler when it resolves <c>PricingRequest.Quantity</c> (the pure
/// <c>PricingEngine</c> takes an already-resolved unit count and does not itself branch on this
/// value — see <c>PricingRequest</c>'s own doc comment). Explicit integer values per architecture
/// rule BE-026.
/// </summary>
public enum PricingUnit
{
    PerHour = 0,
    PerSession = 1,
    PerParticipant = 2,
    PerDay = 3,

    /// <summary>A single flat charge regardless of duration or participant count.</summary>
    Flat = 4,
}
