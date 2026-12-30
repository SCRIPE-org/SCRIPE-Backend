using Core.Domain.Enums;

namespace Core.Domain.Events;

/// <summary>
/// Neutral cross-context fact emitted when RSB has durably confirmed a reservation and bound an
/// immutable CatalogPricing snapshot. It deliberately carries identifiers and booking facts only:
/// CatalogPricing remains authoritative for money and Finance remains authoritative for the
/// receivable it creates from that immutable snapshot.
/// </summary>
public sealed record ReservationCommercialSnapshotBoundEvent(
    Guid TenantId,
    Guid ReservationId,
    Guid PriceSnapshotId,
    Guid SchedulableResourceId,
    Guid FacilityResourceProfileId,
    Guid CustomerContactId,
    Guid PayerContactId,
    Guid? BranchId = null,
    Guid? SiteId = null,
    Guid? DepartmentId = null,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance
) : DomainEvent;
