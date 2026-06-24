using AstraFlow.Mediator;
using Core.Application.Common;
using System.Collections.Generic;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

public sealed record GetSupportedCurrenciesQuery : IQuery<Result<List<SupportedCurrencyResponse>>>;

public sealed record SupportedCurrencyResponse(string Code, int Value);
