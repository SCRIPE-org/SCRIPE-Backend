using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Precondition validation helpers for <see cref="ConfirmedReservationChangeCommandHandlerBase"/>.
/// </summary>
public abstract partial class ConfirmedReservationChangeCommandHandlerBase
{
    private async Task<Result> ValidateChangePreconditionsAsync(
        Reservation reservation,
        SchedulableResource target,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid? priceQuoteId,
        bool requiresSameResource,
        bool requiresSameInterval,
        CancellationToken ct
    )
    {
        if (reservation.Status != ReservationStatus.Confirmed)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForChangeOperation"]
            );

        var canUseCatalogPricing = _priceSnapshots is not null;
        if (
            canUseCatalogPricing
            && _capabilityResolver is not null
            && reservation.TenantId.HasValue
        )
        {
            var caps = await _capabilityResolver.ResolveAsync(reservation.TenantId.Value, ct);
            canUseCatalogPricing = caps.CanUseNativeCatalogPricing;
        }

        if (priceQuoteId.HasValue && !canUseCatalogPricing)
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.catalogPricingUnavailable"]
            );

        if (reservation.PriceSnapshotId.HasValue)
        {
            if (!canUseCatalogPricing)
                return Error.Validation(
                    ErrorCodes.OperationConflict,
                    _l["booking.catalogPricingUnavailable"]
                );
            if (!priceQuoteId.HasValue)
                return Error.Validation(
                    ErrorCodes.Required,
                    _l["booking.changeOperationPriceQuoteRequired"]
                );
        }
        else if (priceQuoteId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationPriceQuoteUnexpected"]
            );
        }
        if (requiresSameResource && reservation.ResourceId != targetResourceId)
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationCombinedMoveNotSupported"]
            );
        if (
            requiresSameInterval
            && (
                reservation.RequestedStartUtc != targetStartUtc
                || reservation.RequestedEndUtc != targetEndUtc
            )
        )
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationCombinedMoveNotSupported"]
            );
        if (
            reservation.ResourceId == targetResourceId
            && reservation.RequestedStartUtc == targetStartUtc
            && reservation.RequestedEndUtc == targetEndUtc
        )
            return Error.Validation(ErrorCodes.Range, _l["booking.changeOperationNoChange"]);

        if (
            target.ArchivedAtUtc.HasValue
            || target.IsComposite
            || target.Capacity is null
            || target.PublicationStatus != PublicationStatus.Published
        )
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationTargetNotBookable"]
            );

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                target,
                targetStartUtc,
                targetEndUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
                return slotValidation.Error;
        }

        return Result.Success();
    }
}
