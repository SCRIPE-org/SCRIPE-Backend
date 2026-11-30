using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Delivery instance of a Program for a specific branch and season/term.
/// Enforces capacity invariants and operational lifecycle with concurrency token protection.
/// </summary>
public sealed class ProgramOffering : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid ProgramId { get; set; }

    /// <summary>
    /// Branch where this offering is delivered (references OrganizationCore).
    /// </summary>
    public Guid BranchId { get; set; }

    /// <summary>
    /// Season/term of delivery.
    /// </summary>
    public Guid SeasonId { get; set; }

    /// <summary>
    /// Optional manual external location (no Venue dependency).
    /// </summary>
    public Guid? ExternalLocationId { get; set; }

    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    public int MaxCapacity { get; set; }
    public int MinCapacity { get; set; } = 1;
    public int EnrolledCount { get; set; }

    /// <summary>
    /// Reference to canonical PriceDefinition in CatalogPricing module.
    /// </summary>
    public Guid? CatalogPriceDefinitionId { get; set; }

    public OfferingStatus Status { get; set; } = OfferingStatus.Draft;

    /// <summary>
    /// Optimistic concurrency token for atomic seat reservation at the database persistence boundary.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
