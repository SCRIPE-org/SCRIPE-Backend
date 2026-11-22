using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Command payload record used to execute state changes for refresh exchange rates command.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
public sealed record RefreshExchangeRatesCommand : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
