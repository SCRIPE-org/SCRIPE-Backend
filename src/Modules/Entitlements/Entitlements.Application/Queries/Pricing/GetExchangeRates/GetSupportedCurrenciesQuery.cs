using AstraFlow.Mediator;
using Core.Application.Common;
using System.Collections.Generic;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Query to fetch get supported currencies information.
/// </summary>
public sealed record GetSupportedCurrenciesQuery : IQuery<Result<List<SupportedCurrencyResponse>>>;

/// <summary>
/// Data transfer object representing a supported currency response.
/// </summary>
public sealed record SupportedCurrencyResponse(string Code, int Value);
