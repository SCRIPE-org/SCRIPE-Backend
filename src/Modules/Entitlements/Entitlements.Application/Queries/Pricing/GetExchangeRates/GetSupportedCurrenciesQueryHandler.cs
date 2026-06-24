using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Handles the execution of the <see cref="GetSupportedCurrencies"/> query.
/// </summary>
public sealed class GetSupportedCurrenciesQueryHandler
    : IRequestHandler<GetSupportedCurrenciesQuery, Result<List<SupportedCurrencyResponse>>>
{
    public Task<Result<List<SupportedCurrencyResponse>>> Handle(GetSupportedCurrenciesQuery request, CancellationToken ct)
    {
        var currencies = Enum.GetValues<Currency>()
            .Select(c => new SupportedCurrencyResponse(c.ToString(), (int)c))
            .ToList();

        return Task.FromResult<Result<List<SupportedCurrencyResponse>>>(currencies);
    }
}
