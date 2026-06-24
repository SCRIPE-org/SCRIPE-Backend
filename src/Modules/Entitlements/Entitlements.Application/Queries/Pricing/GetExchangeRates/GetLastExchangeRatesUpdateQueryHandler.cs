using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Handles the execution of the <see cref="GetLastExchangeRatesUpdate"/> query.
/// </summary>
public sealed class GetLastExchangeRatesUpdateQueryHandler
    : IRequestHandler<GetLastExchangeRatesUpdateQuery, Result<DateTime?>>
{
    private readonly ICurrencyExchangeService _exchangeService;

    public GetLastExchangeRatesUpdateQueryHandler(ICurrencyExchangeService exchangeService)
    {
        _exchangeService = exchangeService;
    }

    public async Task<Result<DateTime?>> Handle(GetLastExchangeRatesUpdateQuery request, CancellationToken ct)
    {
        var lastUpdated = await _exchangeService.GetLastUpdateTimeAsync();
        return lastUpdated;
    }
}
