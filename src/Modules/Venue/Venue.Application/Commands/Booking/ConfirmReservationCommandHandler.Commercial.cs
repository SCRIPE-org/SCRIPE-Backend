using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;

namespace Venue.Application.Commands;

/// <summary>
/// Capability resolution and commercial settlement negotiation helpers for
/// <see cref="ConfirmReservationCommandHandler"/>.
/// </summary>
public sealed partial class ConfirmReservationCommandHandler
{
    private sealed record CommercialConfirmationPlan(
        Guid? PriceQuoteId,
        CommercialSettlementMode SettlementMode,
        string? ExternalSettlementReference
    );

    private async Task<Result<CommercialConfirmationPlan>> ResolveCommercialPlanAsync(
        Guid tenantId,
        ConfirmReservationCommand request,
        CancellationToken ct
    )
    {
        var capabilities = await ResolveCapabilitiesAsync(tenantId, ct);

        Guid? priceQuoteId = null;
        if (!string.IsNullOrWhiteSpace(request.PriceQuoteId))
        {
            if (!capabilities.CanUseNativeCatalogPricing || _priceSnapshots is null)
            {
                return Error.Validation(
                    ErrorCodes.OperationConflict,
                    _l["booking.catalogPricingUnavailable"]
                );
            }

            priceQuoteId = _idEncryption.TryDecrypt(request.PriceQuoteId);
            if (!priceQuoteId.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("priceQuote") }]
                );
            }
        }
        else if (capabilities.CanUseNativeCatalogPricing && _priceSnapshots is not null)
        {
            return Error.Validation(ErrorCodes.Required, _l["booking.priceQuoteRequired"]);
        }

        if (
            request.SettlementMode == CommercialSettlementMode.NativeFinance
            && !priceQuoteId.HasValue
        )
        {
            return !capabilities.CanUseNativeCatalogPricing || _priceSnapshots is null
                ? Error.Validation(
                    ErrorCodes.OperationConflict,
                    _l["booking.catalogPricingUnavailable"]
                )
                : Error.Validation(ErrorCodes.Required, _l["booking.priceQuoteRequired"]);
        }

        // When a CatalogPricing quote is present, treat confirmation as priced (>0) so automatic
        // mode negotiation selects NativeFinance/ExternalSettlement rather than silently degrading
        // to FreeNonCommercial. When no quote exists, totalAmount is 0m.
        var assumedAmount = priceQuoteId.HasValue ? 1m : 0m;
        var modeResult = await ResolveSettlementModeAsync(
            capabilities,
            request.SettlementMode,
            assumedAmount,
            ct
        );
        if (!modeResult.IsSuccess)
        {
            return Result.Failure<CommercialConfirmationPlan>(modeResult.Error);
        }

        var externalRef = string.IsNullOrWhiteSpace(request.ExternalSettlementReference)
            ? null
            : request.ExternalSettlementReference.Trim();
        if (externalRef is not null)
        {
            if (externalRef.Length > 200)
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    _l["booking.externalSettlementReferenceInvalid"]
                );
            }

            if (modeResult.Value != CommercialSettlementMode.ExternalSettlement)
            {
                return Error.Validation(
                    ErrorCodes.OperationConflict,
                    _l["booking.externalSettlementInvalidMode"]
                );
            }
        }

        return new CommercialConfirmationPlan(priceQuoteId, modeResult.Value, externalRef);
    }

    private async Task<CommercialCapabilities> ResolveCapabilitiesAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (_capabilityResolver is not null)
        {
            return await _capabilityResolver.ResolveAsync(tenantId, ct);
        }

        // Legacy unit-test fallback when no capability resolver is supplied.
        var hasPriceSnapshots = _priceSnapshots is not null;
        return new CommercialCapabilities(
            tenantId,
            CatalogPricingDeployed: hasPriceSnapshots,
            CatalogPricingEnabled: hasPriceSnapshots,
            FinanceDeployed: hasPriceSnapshots,
            FinanceEnabled: hasPriceSnapshots,
            VenueDeployed: true,
            VenueEnabled: true,
            SportsCoreDeployed: true,
            SportsCoreEnabled: true
        );
    }

    private async Task<Result<CommercialSettlementMode>> ResolveSettlementModeAsync(
        CommercialCapabilities capabilities,
        CommercialSettlementMode? requestedMode,
        decimal totalAmount,
        CancellationToken ct
    )
    {
        if (_capabilityResolver is not null)
        {
            return await _capabilityResolver.ResolveSettlementModeAsync(
                capabilities.TenantId,
                requestedMode,
                totalAmount,
                ct
            );
        }

        if (totalAmount < 0m)
        {
            return Error.Validation(ErrorCodes.Range, _l["booking.externalSettlementInvalidMode"]);
        }

        if (requestedMode.HasValue)
        {
            return capabilities.SupportsSettlementMode(requestedMode.Value, totalAmount)
                ? Result.Success(requestedMode.Value)
                : Error.Validation(
                    ErrorCodes.OperationConflict,
                    _l["booking.externalSettlementInvalidMode"]
                );
        }

        return Result.Success(capabilities.GetDefaultSettlementMode(totalAmount));
    }

    private async Task<Guid?> ResolveSiteIdAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct
    )
    {
        if (_facilityProfiles is null || facilityResourceProfileId == Guid.Empty)
        {
            return null;
        }

        var profile = await _facilityProfiles.GetByIdAsync(tenantId, facilityResourceProfileId, ct);
        return profile.IsSuccess && profile.Value.SiteId != Guid.Empty
            ? profile.Value.SiteId
            : null;
    }
}
