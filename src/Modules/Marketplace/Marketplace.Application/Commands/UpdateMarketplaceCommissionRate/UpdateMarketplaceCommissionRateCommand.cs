using Core.Application.Abstractions;

namespace Marketplace.Application.Commands.UpdateMarketplaceCommissionRate;

/// <summary>
/// Update the platform-wide default marketplace commission rate.
/// Per-edition and per-developer overrides still take priority over this value -- see
/// MarketplaceCommissionRateResolver's resolution chain. Platform-admin action, not
/// tenant-scoped, so unlike RetryFailedPayoutCommand this does not implement
/// IRequireFeature.
/// </summary>
public sealed record UpdateMarketplaceCommissionRateCommand(decimal Rate) : ICommand;
