using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Command to refresh exchange rates.
/// </summary>
public sealed record RefreshExchangeRatesCommand : ICommand;
