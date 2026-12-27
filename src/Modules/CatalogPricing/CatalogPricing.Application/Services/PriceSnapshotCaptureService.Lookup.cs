using CatalogPricing.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CatalogPricing.Application.Services;

public sealed partial class PriceSnapshotCaptureService
{
    public async Task<Result<ConfirmedPriceSnapshotSummary>> GetConfirmedAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    )
    {
        var snapshot = await _snapshots.GetByIdAsync(priceSnapshotId, ct);
        if (
            snapshot is null
            || snapshot.IsDeleted
            || snapshot.TenantId != tenantId
            || snapshot.Status != PriceSnapshotStatus.Bound
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);
        }

        return new ConfirmedPriceSnapshotSummary(
            snapshot.Id,
            tenantId,
            snapshot.ReservationId,
            snapshot.ResourceId,
            snapshot.PayerContactId,
            snapshot.CurrencyCode,
            snapshot.GrandTotal,
            IsBound: true,
            BranchId: snapshot.BranchId,
            SiteId: snapshot.SiteId,
            DepartmentId: snapshot.DepartmentId,
            FacilityResourceProfileId: snapshot.FacilityResourceProfileId,
            SourceEntityTypeKey: snapshot.SourceEntityTypeKey,
            SourceEntityId: snapshot.SourceEntityId
        );
    }

    public async Task<Result<ConfirmedPriceSnapshotDetail>> GetConfirmedDetailAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    )
    {
        var summary = await GetConfirmedAsync(tenantId, priceSnapshotId, ct);
        if (!summary.IsSuccess)
            return summary.Error;

        var snapshot = await _snapshots.GetByIdAsync(priceSnapshotId, ct);
        if (snapshot is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["pricing.snapshotNotFound"]);

        var lines = await _snapshotLines.GetBySnapshotIdAsync(priceSnapshotId, ct);
        if (lines.Count == 0)
            return Error.Conflict(ErrorCodes.OperationConflict, _l["pricing.quoteLinesRequired"]);

        return new ConfirmedPriceSnapshotDetail(
            summary.Value,
            snapshot.SubtotalAmount,
            snapshot.DiscountAmount,
            snapshot.TaxAmount,
            snapshot.RoundingAdjustment,
            lines
                .Select(line => new ConfirmedPriceSnapshotLine(
                    line.Id,
                    line.Description,
                    ToCommercialLineKind(line.LineType),
                    line.Amount,
                    line.SortOrder
                ))
                .ToArray()
        );
    }

    private Error? ValidateCaptureRequest(
        PriceSnapshotCaptureRequest request,
        out string? normalizedSourceTypeKey
    )
    {
        normalizedSourceTypeKey = null;
        var hasTypeKey = request.SourceEntityTypeKey is not null;
        var hasSourceId = request.SourceEntityId.HasValue;
        if (hasTypeKey != hasSourceId)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.snapshotInputInvalid"]
            );

        if (hasTypeKey)
        {
            normalizedSourceTypeKey = request.SourceEntityTypeKey!.Trim();
            if (
                string.IsNullOrWhiteSpace(normalizedSourceTypeKey)
                || normalizedSourceTypeKey.Length > 128
                || request.SourceEntityId == Guid.Empty
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["pricing.snapshotInputInvalid"]
                );
            }

            if (_entityTypes is null || !_entityTypes.IsRegistered(normalizedSourceTypeKey))
            {
                return Error.Validation(
                    ErrorCodes.UnknownEntityType,
                    _l["pricing.unknownSourceEntityType"]
                );
            }
        }

        if (
            request.TenantId == Guid.Empty
            || request.PriceQuoteId == Guid.Empty
            || request.ReservationId == Guid.Empty
            || (request.ResourceId == Guid.Empty && normalizedSourceTypeKey is null)
            || request.PayerContactId == Guid.Empty
            || request.Quantity < 1
            || request.RequestedEndUtc <= request.RequestedStartUtc
            || string.IsNullOrWhiteSpace(request.IdempotencyKey)
            || request.IdempotencyKey.Length > 120
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["pricing.snapshotInputInvalid"]
            );
        }

        return null;
    }

    private static bool MatchesTargetResource(
        PriceQuote quote,
        ResourceRentalOffering? rental,
        Guid requestResourceId,
        string? normalizedSourceTypeKey
    )
    {
        if (quote.SchedulableResourceId.HasValue || rental is not null)
        {
            return rental is not null
                && !rental.IsDeleted
                && quote.SchedulableResourceId == requestResourceId
                && rental.ResourceId == requestResourceId;
        }

        return normalizedSourceTypeKey is not null || quote.SourceEntityTypeKey is not null;
    }

    private static PriceSnapshot BuildSnapshot(
        PriceSnapshotCaptureRequest request,
        PriceQuote quote,
        Offering offering,
        string normalizedIdempotencyKey,
        string? normalizedSourceTypeKey
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            PriceQuoteId = quote.Id,
            OfferingId = quote.OfferingId,
            ReservationId = request.ReservationId,
            ResourceId = request.ResourceId,
            PayerContactId = request.PayerContactId,
            Quantity = request.Quantity,
            RequestedStartUtc = request.RequestedStartUtc,
            RequestedEndUtc = request.RequestedEndUtc,
            CurrencyCode = quote.CurrencyCode,
            SubtotalAmount = quote.SubtotalAmount,
            DiscountAmount = quote.DiscountAmount,
            TaxAmount = quote.TaxAmount,
            RoundingAdjustment = quote.RoundingAdjustment,
            GrandTotal = quote.GrandTotal,
            CaptureIdempotencyKey = normalizedIdempotencyKey,
            Status = PriceSnapshotStatus.PendingBinding,
            CapturedAtUtc = DateTime.UtcNow,
            BranchId = request.BranchId ?? quote.BranchId ?? offering.BranchId,
            SiteId = request.SiteId ?? quote.SiteId ?? offering.SiteId,
            DepartmentId = request.DepartmentId ?? quote.DepartmentId ?? offering.DepartmentId,
            FacilityResourceProfileId = request.FacilityResourceProfileId
                ?? quote.FacilityResourceProfileId,
            SourceEntityTypeKey = normalizedSourceTypeKey ?? quote.SourceEntityTypeKey,
            SourceEntityId = request.SourceEntityId ?? quote.SourceEntityId,
        };

    private static CommercialSnapshotLineKind ToCommercialLineKind(PriceQuoteLineType lineType) =>
        lineType switch
        {
            PriceQuoteLineType.BaseCharge => CommercialSnapshotLineKind.Charge,
            PriceQuoteLineType.Discount => CommercialSnapshotLineKind.Discount,
            PriceQuoteLineType.Tax => CommercialSnapshotLineKind.Tax,
            PriceQuoteLineType.RoundingAdjustment => CommercialSnapshotLineKind.RoundingAdjustment,
            PriceQuoteLineType.Fee => CommercialSnapshotLineKind.Fee,
            PriceQuoteLineType.ManualAdjustment => CommercialSnapshotLineKind.ManualAdjustment,
            _ => throw new ArgumentOutOfRangeException(
                nameof(lineType),
                lineType,
                "Unknown commercial line kind."
            ),
        };

    private static bool MatchesCaptureIntent(
        PriceSnapshot snapshot,
        PriceSnapshotCaptureRequest request,
        string? normalizedSourceTypeKey
    ) =>
        snapshot.TenantId == request.TenantId
        && snapshot.PriceQuoteId == request.PriceQuoteId
        && snapshot.ReservationId == request.ReservationId
        && snapshot.ResourceId == request.ResourceId
        && snapshot.PayerContactId == request.PayerContactId
        && snapshot.Quantity == request.Quantity
        && snapshot.RequestedStartUtc == request.RequestedStartUtc
        && snapshot.RequestedEndUtc == request.RequestedEndUtc
        && string.Equals(
            snapshot.SourceEntityTypeKey,
            normalizedSourceTypeKey ?? snapshot.SourceEntityTypeKey,
            StringComparison.OrdinalIgnoreCase
        )
        && (!request.SourceEntityId.HasValue || snapshot.SourceEntityId == request.SourceEntityId);
}
