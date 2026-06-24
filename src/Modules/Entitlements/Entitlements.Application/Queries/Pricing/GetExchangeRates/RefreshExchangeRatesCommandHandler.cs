using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Handles the execution of the <see cref="RefreshExchangeRates"/> command.
/// </summary>
public sealed class RefreshExchangeRatesCommandHandler
    : IRequestHandler<RefreshExchangeRatesCommand, Result>
{
    private readonly ICurrencyExchangeService _exchangeService;

    public RefreshExchangeRatesCommandHandler(ICurrencyExchangeService exchangeService)
    {
        _exchangeService = exchangeService;
    }

    public async Task<Result> Handle(RefreshExchangeRatesCommand request, CancellationToken ct)
    {
        await _exchangeService.RefreshRatesAsync();
        return Result.Success();
    }
}
