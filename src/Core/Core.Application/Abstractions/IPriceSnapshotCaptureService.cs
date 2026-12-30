using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Neutral CatalogPricing contract for the controlled booking-confirmation workflow. No Catalog
/// aggregate or persistence type crosses this boundary.
/// </summary>
public sealed record PriceSnapshotCaptureRequest(
    Guid TenantId,
    Guid PriceQuoteId,
    Guid ReservationId,
    Guid ResourceId,
    Guid PayerContactId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string IdempotencyKey,
    Guid? ActorId,
    Guid? BranchId = null,
    Guid? SiteId = null,
    Guid? DepartmentId = null,
    Guid? FacilityResourceProfileId = null,
    string? SourceEntityTypeKey = null,
    Guid? SourceEntityId = null
);

/// <summary>
/// Represents the PriceSnapshotCaptureResult type.
/// </summary>
public sealed record PriceSnapshotCaptureResult(
    Guid PriceSnapshotId,
    bool WasIdempotentReplay,
    string? CurrencyCode = null,
    decimal? GrandTotal = null
);

/// <summary>Read-only, minimal commercial commitment fact used by Finance to issue a receivable.
/// CatalogPricing remains the only owner of the snapshot and its lines.</summary>
/// <summary>
/// Represents the ConfirmedPriceSnapshotSummary type.
/// </summary>
public sealed record ConfirmedPriceSnapshotSummary(
    Guid PriceSnapshotId,
    Guid TenantId,
    Guid ReservationId,
    Guid ResourceId,
    Guid PayerContactId,
    string CurrencyCode,
    decimal GrandTotal,
    bool IsBound,
    Guid? BranchId = null,
    Guid? SiteId = null,
    Guid? DepartmentId = null,
    Guid? FacilityResourceProfileId = null,
    string? SourceEntityTypeKey = null,
    Guid? SourceEntityId = null
);

/// <summary>
/// Stable, neutral classification for immutable commercial lines. This belongs to the Core
/// contract rather than exposing CatalogPricing's persistence enum to Finance.
/// </summary>
public enum CommercialSnapshotLineKind
{
    Charge = 0,
    Discount = 1,
    Tax = 2,
    RoundingAdjustment = 3,
    Fee = 4,
    ManualAdjustment = 5,
}

/// <summary>One immutable line from a bound commercial snapshot.</summary>
/// <summary>
/// Represents the ConfirmedPriceSnapshotLine type.
/// </summary>
public sealed record ConfirmedPriceSnapshotLine(
    Guid PriceSnapshotLineId,
    string Description,
    CommercialSnapshotLineKind Kind,
    decimal Amount,
    int SortOrder
);

/// <summary>
/// Full immutable snapshot fact required to materialize a Finance receivable. It is intentionally
/// a read contract: no CatalogPricing entity, repository, or DbContext crosses the boundary.
/// </summary>
public sealed record ConfirmedPriceSnapshotDetail(
    ConfirmedPriceSnapshotSummary Summary,
    decimal SubtotalAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal RoundingAdjustment,
    IReadOnlyList<ConfirmedPriceSnapshotLine> Lines
);

/// <summary>
/// Represents the IPriceSnapshotCaptureService type.
/// </summary>
public interface IPriceSnapshotCaptureService
{
    Task<Result<PriceSnapshotCaptureResult>> CapturePendingAsync(
        PriceSnapshotCaptureRequest request,
        CancellationToken ct = default
    );

    Task<Result> MarkBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        Guid? actorId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Represents the IPriceSnapshotFinanceReader type.
/// </summary>
public interface IPriceSnapshotFinanceReader
{
    Task<Result<ConfirmedPriceSnapshotSummary>> GetConfirmedAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    );

    Task<Result<ConfirmedPriceSnapshotDetail>> GetConfirmedDetailAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    );
}
