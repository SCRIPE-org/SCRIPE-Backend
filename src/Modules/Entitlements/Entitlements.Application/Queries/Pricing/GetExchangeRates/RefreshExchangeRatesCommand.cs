using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Command payload record used to execute state changes for refresh exchange rates command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
public sealed record RefreshExchangeRatesCommand : ICommand;
