using Core.Application.Abstractions;

namespace Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;

/// <summary>
/// Update the platform-wide default marketplace commission rate.
/// Per-edition and per-developer overrides still take priority over this value -- see
/// MarketplaceCommissionRateResolver's resolution chain. Platform-admin action, not
/// tenant-scoped, so unlike RetryFailedPayoutCommand this does not implement
/// IRequireFeature.
/// </summary>
/// <remarks>
/// Implements <see cref="IBlanketRestrictedWrite"/>, not the precise per-property
/// <see cref="IHasRestrictableFields"/> check -- <see cref="Rate"/> (persisted as
/// <c>MarketplaceCommissionSettings.GlobalCommissionRate</c>) is a required decimal validated to
/// 0.00-0.50, and <c>0m</c> is itself a real, deliberate commission rate on this platform-wide
/// singleton, not merely the CLR default. A precise "non-default means sent" check cannot
/// distinguish an intentional 0% rate from "not sent" for this field, so this is a genuine
/// default-value collision (not a heuristic default) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> §1/Wave 4 -- same reasoning as
/// the already-shipped <c>UpdateGlobalCommissionRateCommand</c> in Entitlements. Shares the
/// "appfinancials" resource key with <see cref="Marketplace.Application.Commands.ProcessPayoutCommand"/>
/// and <see cref="Marketplace.Application.Commands.RetryFailedPayoutCommand"/> (all three are
/// fronted by <c>AppFinancialsController</c>, which carries no explicit <c>[Resource]</c>
/// attribute) -- a restriction configured on this key refuses this command's entire write the
/// instant any field is restricted for "appfinancials", regardless of whether that field is
/// <see cref="Rate"/> itself.
/// </remarks>
public sealed record UpdateMarketplaceCommissionRateCommand(decimal Rate)
    : ICommand,
        IBlanketRestrictedWrite
{
    public string RestrictableResource => "appfinancials";
}
