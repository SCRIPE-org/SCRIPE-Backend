using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Pricing.GetExchangeRates;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Executes read operations to resolve the <see cref="GetExchangeRates"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetExchangeRatesQueryHandler
    : IRequestHandler<GetExchangeRatesQuery, Result<Dictionary<string, decimal>>>
{
    private readonly ICurrencyExchangeService _exchangeService;

    public GetExchangeRatesQueryHandler(ICurrencyExchangeService exchangeService)
    {
        _exchangeService = exchangeService;
    }

    public async Task<Result<Dictionary<string, decimal>>> Handle(
        GetExchangeRatesQuery request,
        CancellationToken ct
    )
    {
        var rates = await _exchangeService.GetAllRatesAsync(request.BaseCurrency);

        // Convert from Currency enum keys to string keys for serialization
        var result = rates.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value);

        return result;
    }
}
