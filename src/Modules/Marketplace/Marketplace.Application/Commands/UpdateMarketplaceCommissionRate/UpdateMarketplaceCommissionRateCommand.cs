using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;

/// <summary>
/// Update the platform-wide default marketplace commission rate.
/// Per-edition and per-developer overrides still take priority over this value -- see
/// MarketplaceCommissionRateResolver's resolution chain. Requires <c>Marketplace.Enabled</c>
/// (platform super-admins operating without a tenant context bypass tenant feature gates in
/// <c>FeatureCheckBehavior</c>, matching <see cref="RetryFailedPayoutCommand"/>).
/// </summary>
/// <remarks>
/// Implements <see cref="IBlanketRestrictedWrite"/>, not the precise per-property
/// <see cref="IHasRestrictableFields"/> check -- <see cref="Rate"/> (persisted as
/// <c>MarketplaceCommissionSettings.GlobalCommissionRate</c>) is a required decimal validated to
/// 0.00-0.50, and <c>0m</c> is itself a real, deliberate commission rate on this platform-wide
/// singleton, not merely the CLR default. A precise "non-default means sent" check cannot
/// distinguish an intentional 0% rate from "not sent" for this field, so this is a genuine
/// default-value collision handling pattern consistent with platform financial settings. Shares the
/// "appfinancials" resource key with <see cref="Marketplace.Application.Commands.ProcessPayoutCommand"/>
/// and <see cref="Marketplace.Application.Commands.RetryFailedPayoutCommand"/> (all three are
/// fronted by <c>AppFinancialsController</c>, which carries no explicit <c>[Resource]</c>
/// attribute) -- a restriction configured on this key refuses this command's entire write the
/// instant any field is restricted for "appfinancials", regardless of whether that field is
/// <see cref="Rate"/> itself.
/// </remarks>
public sealed record UpdateMarketplaceCommissionRateCommand(decimal Rate)
    : ICommand,
        IRequireFeature,
        IBlanketRestrictedWrite,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Marketplace.Enabled";

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RestrictableResource => "appfinancials";

    /// <summary>
    /// Cache prefixes invalidated after updating marketplace commission rate.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["Marketplace:"];
}
