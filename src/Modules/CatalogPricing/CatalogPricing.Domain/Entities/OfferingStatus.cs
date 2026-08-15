namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Publication status of an <see cref="Offering"/>. Names match the
/// <c>catalog-pricing.publish-offering</c> / <c>catalog-pricing.retire-offering</c> capabilities
/// (Architecture Map §10.1) precisely so the command names and the status values read as the same
/// vocabulary. Explicit integer values per architecture rule BE-026.
/// </summary>
public enum OfferingStatus
{
    Draft = 0,
    Published = 1,
    Retired = 2,
}
