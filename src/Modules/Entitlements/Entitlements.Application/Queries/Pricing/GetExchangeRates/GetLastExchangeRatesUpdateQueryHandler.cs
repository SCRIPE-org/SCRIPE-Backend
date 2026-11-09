using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Executes read operations to resolve the <see cref="GetLastExchangeRatesUpdate"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetLastExchangeRatesUpdateQueryHandler
    : IRequestHandler<GetLastExchangeRatesUpdateQuery, Result<DateTime?>>
{
    private readonly ICurrencyExchangeService _exchangeService;

    public GetLastExchangeRatesUpdateQueryHandler(ICurrencyExchangeService exchangeService)
    {
        _exchangeService = exchangeService;
    }

    public async Task<Result<DateTime?>> Handle(
        GetLastExchangeRatesUpdateQuery request,
        CancellationToken ct
    )
    {
        var lastUpdated = await _exchangeService.GetLastUpdateTimeAsync();
        return lastUpdated;
    }
}
