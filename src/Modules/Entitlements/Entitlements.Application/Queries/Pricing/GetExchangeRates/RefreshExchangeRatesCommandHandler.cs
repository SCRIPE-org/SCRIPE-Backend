using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Executes the business operations for processing the <see cref="RefreshExchangeRates"/> command.
/// Coordinates mutations and saves modifications into repository storage.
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
