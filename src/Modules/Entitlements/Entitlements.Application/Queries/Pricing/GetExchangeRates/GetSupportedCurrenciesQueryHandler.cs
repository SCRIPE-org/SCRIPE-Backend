using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Executes read operations to resolve the <see cref="GetSupportedCurrencies"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSupportedCurrenciesQueryHandler
    : IRequestHandler<GetSupportedCurrenciesQuery, Result<List<SupportedCurrencyResponse>>>
{
    public Task<Result<List<SupportedCurrencyResponse>>> Handle(
        GetSupportedCurrenciesQuery request,
        CancellationToken ct
    )
    {
        var currencies = Enum.GetValues<Currency>()
            .Select(c => new SupportedCurrencyResponse(c.ToString(), (int)c))
            .ToList();

        return Task.FromResult<Result<List<SupportedCurrencyResponse>>>(currencies);
    }
}
