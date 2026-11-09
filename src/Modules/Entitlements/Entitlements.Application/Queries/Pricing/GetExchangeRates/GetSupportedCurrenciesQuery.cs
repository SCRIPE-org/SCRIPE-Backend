using System.Collections.Generic;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Query criteria record used to fetch records for get supported currencies query.
/// Contains fields such as Code.
/// </summary>
public sealed record GetSupportedCurrenciesQuery : IQuery<Result<List<SupportedCurrencyResponse>>>;

/// <summary>
/// Defines utility methods and parameters for the Supported Currency Response component within the identity, billing, or system layers.
/// </summary>
public sealed record SupportedCurrencyResponse(string Code, int Value);
