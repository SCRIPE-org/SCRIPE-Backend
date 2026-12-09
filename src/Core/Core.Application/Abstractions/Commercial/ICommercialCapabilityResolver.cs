using Core.Application.Common;
using Core.Domain.Enums;

namespace Core.Application.Abstractions.Commercial;

/// <summary>
/// Runtime capability snapshot for a tenant combining host module deployment with live
/// tenant feature enablement.
/// </summary>
public sealed record CommercialCapabilities(
    Guid TenantId,
    bool CatalogPricingDeployed,
    bool CatalogPricingEnabled,
    bool FinanceDeployed,
    bool FinanceEnabled,
    bool VenueDeployed,
    bool VenueEnabled,
    bool SportsCoreDeployed,
    bool SportsCoreEnabled
)
{
    public bool CanUseNativeCatalogPricing => CatalogPricingDeployed && CatalogPricingEnabled;
    public bool CanUseNativeFinance => FinanceDeployed && FinanceEnabled;
    public bool CanUseVenue => VenueDeployed && VenueEnabled;
    public bool CanUseSportsCore => SportsCoreDeployed && SportsCoreEnabled;

    public CommercialSettlementMode DefaultSettlementMode =>
        CanUseNativeFinance
            ? CommercialSettlementMode.NativeFinance
            : CommercialSettlementMode.ExternalSettlement;

    public CommercialSettlementMode GetDefaultSettlementMode(decimal totalAmount) =>
        totalAmount == 0m ? CommercialSettlementMode.FreeNonCommercial : DefaultSettlementMode;

    public bool SupportsSettlementMode(CommercialSettlementMode mode, decimal totalAmount) =>
        totalAmount >= 0m
        && mode switch
        {
            CommercialSettlementMode.NativeFinance => CanUseNativeFinance,
            CommercialSettlementMode.ExternalSettlement => !CanUseNativeFinance,
            CommercialSettlementMode.FreeNonCommercial => totalAmount == 0m,
            _ => false,
        };
}

/// <summary>
/// Resolves live commercial capability availability and valid settlement modes for a tenant.
/// </summary>
public interface ICommercialCapabilityResolver
{
    Task<CommercialCapabilities> ResolveAsync(Guid tenantId, CancellationToken ct = default);

    Task<Result<CommercialSettlementMode>> ResolveSettlementModeAsync(
        Guid tenantId,
        CommercialSettlementMode? requestedMode,
        decimal totalAmount,
        CancellationToken ct = default
    );
}
