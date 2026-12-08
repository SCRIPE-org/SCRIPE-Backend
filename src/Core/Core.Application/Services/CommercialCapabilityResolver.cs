using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Services;

/// <summary>
/// Resolves tenant commercial capability availability from DI service registration metadata
/// (<see cref="IServiceProviderIsService"/>) and live <see cref="IFeatureChecker"/> flags in a
/// single pass without instantiating module dependency graphs.
/// </summary>
public sealed class CommercialCapabilityResolver : ICommercialCapabilityResolver
{
    private static readonly string[] CommercialFeatureFlags =
    [
        "CatalogPricing.Enabled",
        "Finance.Enabled",
        "Venue.Enabled",
        "SportsCore.Enabled",
    ];

    private readonly IFeatureChecker _featureChecker;
    private readonly bool _catalogPricingDeployed;
    private readonly bool _financeDeployed;
    private readonly bool _venueDeployed;
    private readonly bool _sportsCoreDeployed;

    public CommercialCapabilityResolver(
        IFeatureChecker featureChecker,
        IServiceProviderIsService? servicePresence = null
    )
    {
        ArgumentNullException.ThrowIfNull(featureChecker);

        _featureChecker = featureChecker;
        _catalogPricingDeployed =
            servicePresence is not null
            && (
                servicePresence.IsService(typeof(ICatalogPricingContract))
                || servicePresence.IsService(typeof(IPriceSnapshotCaptureService))
            );
        _financeDeployed =
            servicePresence is not null
            && (
                servicePresence.IsService(typeof(IFinanceContract))
                || servicePresence.IsService(typeof(IFinanceReservationSummaryReader))
            );
        _venueDeployed =
            servicePresence is not null
            && servicePresence.IsService(typeof(IFacilityResourceProfileReader));
        _sportsCoreDeployed =
            servicePresence is not null && servicePresence.IsService(typeof(ISportsCoreContract));
    }

    public async Task<CommercialCapabilities> ResolveAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return new CommercialCapabilities(
                tenantId,
                _catalogPricingDeployed,
                false,
                _financeDeployed,
                false,
                _venueDeployed,
                false,
                _sportsCoreDeployed,
                false
            );
        }

        var enabledFlags = await _featureChecker.GetEnabledFlagsAsync(
            tenantId,
            CommercialFeatureFlags,
            ct
        );

        return new CommercialCapabilities(
            tenantId,
            _catalogPricingDeployed,
            enabledFlags.Contains("CatalogPricing.Enabled"),
            _financeDeployed,
            enabledFlags.Contains("Finance.Enabled"),
            _venueDeployed,
            enabledFlags.Contains("Venue.Enabled"),
            _sportsCoreDeployed,
            enabledFlags.Contains("SportsCore.Enabled")
        );
    }

    public async Task<Result<CommercialSettlementMode>> ResolveSettlementModeAsync(
        Guid tenantId,
        CommercialSettlementMode? requestedMode,
        decimal totalAmount,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.TenantInvalidContext,
                "Tenant id is required to resolve commercial settlement mode."
            );
        }

        if (totalAmount < 0m)
        {
            return Error.Validation(
                ErrorCodes.Range,
                "Commercial total amount cannot be negative."
            );
        }

        if (requestedMode.HasValue && !Enum.IsDefined(requestedMode.Value))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                "Unknown commercial settlement mode."
            );
        }

        var capabilities = await ResolveAsync(tenantId, ct);
        var effectiveMode = requestedMode ?? capabilities.GetDefaultSettlementMode(totalAmount);

        if (capabilities.SupportsSettlementMode(effectiveMode, totalAmount))
        {
            return effectiveMode;
        }

        return effectiveMode switch
        {
            CommercialSettlementMode.NativeFinance => Error.Conflict(
                ErrorCodes.CommercialNativeFinanceUnavailable,
                "Native SCRIPE Finance settlement is not available for this tenant."
            ),
            CommercialSettlementMode.ExternalSettlement => Error.Conflict(
                ErrorCodes.CommercialExternalSettlementConflict,
                "External settlement cannot be used while native SCRIPE Finance is active for this tenant."
            ),
            CommercialSettlementMode.FreeNonCommercial => Error.Conflict(
                ErrorCodes.CommercialFreeSettlementRequiresZeroTotal,
                "Free non-commercial settlement is only permitted when total amount is zero."
            ),
            _ => Error.Validation(ErrorCodes.InvalidFormat, "Unknown commercial settlement mode."),
        };
    }
}
