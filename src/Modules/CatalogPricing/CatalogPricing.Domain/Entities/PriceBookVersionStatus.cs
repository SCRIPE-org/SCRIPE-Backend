namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Lifecycle status of a <see cref="PriceBookVersion"/>. A version is mutable only in
/// <see cref="Draft"/>; once <see cref="Published"/> it is immutable for the remainder of its
/// life (Architecture Map §4.3: "immutable once published, effective-dated") — later corrections
/// are made by publishing a new version, never by editing a published one. Explicit integer values
/// per architecture rule BE-026.
/// </summary>
public enum PriceBookVersionStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2,
}
